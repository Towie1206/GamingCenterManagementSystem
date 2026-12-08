using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.Data.SqlClient;

namespace GamingCenterManagementSystem
{
    public sealed record ServiceCombo(string Name, decimal Price, string Food, string Drink);

    public sealed class ServiceComboManager
    {
        public static IReadOnlyList<ServiceCombo> Combos { get; } = Array.AsReadOnly(new[]
        {
            new ServiceCombo("Night Owl Combo", 40000m, "Instant Noodles w/ Egg & Sausage", "Red Bull / Sting"),
            new ServiceCombo("Energy Boost Combo", 50000m, "Crispy Chicken Rice", "Iced Milk Coffee / Soft Drink")
        });

        public static bool MatchesIngredient(int comboIndex, bool food, string? name, string? category = null)
        {
            if (string.IsNullOrWhiteSpace(name) || comboIndex < 0 || comboIndex >= Combos.Count) return false;
            if (!string.IsNullOrWhiteSpace(category))
            {
                string trimmed = category.Trim();
                return food
                    ? trimmed.Equals("Food", StringComparison.OrdinalIgnoreCase)
                      || trimmed.Equals("Snacks", StringComparison.OrdinalIgnoreCase)
                      || trimmed.Equals("Đồ ăn", StringComparison.OrdinalIgnoreCase)
                    : trimmed.Equals("Drinks", StringComparison.OrdinalIgnoreCase)
                      || trimmed.Equals("Drink", StringComparison.OrdinalIgnoreCase)
                      || trimmed.Equals("Đồ uống", StringComparison.OrdinalIgnoreCase);
            }
            string[] keywords = (comboIndex, food) switch
            {
                (0, true) => new[] { "Noodle", "Mì" },
                (1, true) => new[] { "Rice", "Cơm" },
                (0, false) => new[] { "Red Bull", "Sting", "Bò húc" },
                _ => new[] { "Coffee", "Cà phê", "Cola", "Coca" }
            };
            return keywords.Any(keyword => name.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        private readonly Func<SqlConnection> connectionFactory;
        public ServiceComboManager() : this(Database.GetConnection) { }
        public ServiceComboManager(Func<SqlConnection> connectionFactory)
        {
            this.connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        }

        // Allocate the fixed bundle price across two inventory lines, conserving cents.
        public static (decimal Food, decimal Drink) AllocatePrice(decimal price, decimal foodPrice, decimal drinkPrice)
        {
            if (price < 0 || foodPrice < 0 || drinkPrice < 0)
                throw new ArgumentOutOfRangeException(nameof(price));
            decimal total = foodPrice + drinkPrice;
            decimal food = Math.Round(total == 0 ? price / 2 : price * (foodPrice / total), 2,
                MidpointRounding.AwayFromZero);
            return (food, price - food);
        }

        public void Order(int comboIndex, int sessionId, int foodId, int drinkId, int quantity)
        {
            if (comboIndex < 0 || comboIndex >= Combos.Count || quantity < 1 || quantity > 100
                || sessionId <= 0 || foodId <= 0 || drinkId <= 0 || foodId == drinkId)
                throw new ArgumentException("Please select a combo, an active session, and two distinct items; quantity must be 1 to 100.");

            ServiceCombo combo = Combos[comboIndex];
            using var connection = connectionFactory();
            connection.Open();
            using var transaction = connection.BeginTransaction();
            using (var command = new SqlCommand(
                "SELECT Status FROM dbo.GamingSession WITH (UPDLOCK,HOLDLOCK) WHERE SessionId=@Id",
                connection, transaction))
            {
                command.Parameters.Add("@Id", SqlDbType.Int).Value = sessionId;
                if (!string.Equals(command.ExecuteScalar() as string, "Active", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Session is already closed or does not exist.");
            }

            var prices = new Dictionary<int, decimal>();
            foreach (int id in new[] { foodId, drinkId }.OrderBy(id => id))
            {
                using var command = new SqlCommand(
                    "SELECT UnitPrice,StockQuantity,IsActive,ServiceName,Category FROM dbo.ServiceItem WITH (UPDLOCK,HOLDLOCK) WHERE ServiceId=@Id",
                    connection, transaction);
                command.Parameters.Add("@Id", SqlDbType.Int).Value = id;
                using var reader = command.ExecuteReader();
                if (!reader.Read() || !reader.GetBoolean(2) || reader.GetInt32(1) < quantity)
                    throw new InvalidOperationException("One of the selected items is inactive or out of stock.");
                if (!MatchesIngredient(comboIndex, id == foodId, reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4)))
                    throw new InvalidOperationException("Selected item is not eligible for this combo.");
                prices.Add(id, reader.GetDecimal(0));
            }

            bool hasOrderStatus = false;
            using (var colCmd = new SqlCommand(
                "SELECT CASE WHEN COL_LENGTH('dbo.SessionService', 'OrderStatus') IS NOT NULL THEN 1 ELSE 0 END",
                connection, transaction))
            {
                object? val = colCmd.ExecuteScalar();
                hasOrderStatus = val != null && val != DBNull.Value && Convert.ToInt32(val) == 1;
            }

            var allocation = AllocatePrice(combo.Price, prices[foodId], prices[drinkId]);
            string insertLineSql = hasOrderStatus
                ? @"UPDATE dbo.ServiceItem SET StockQuantity=StockQuantity-@Quantity WHERE ServiceId=@Id;
                    INSERT dbo.SessionService(SessionId,ServiceId,Quantity,UnitPrice,TotalPrice,OrderedAt,Note,OrderStatus)
                    VALUES(@SessionId,@Id,@Quantity,@Price,@Total,GETDATE(),@Note,N'Pending');"
                : @"UPDATE dbo.ServiceItem SET StockQuantity=StockQuantity-@Quantity WHERE ServiceId=@Id;
                    INSERT dbo.SessionService(SessionId,ServiceId,Quantity,UnitPrice,TotalPrice,OrderedAt,Note)
                    VALUES(@SessionId,@Id,@Quantity,@Price,@Total,GETDATE(),@Note);";
            foreach (var line in new[] { (Id: foodId, Price: allocation.Food), (Id: drinkId, Price: allocation.Drink) })
            {
                using var command = new SqlCommand(insertLineSql, connection, transaction);
                command.Parameters.Add("@Id", SqlDbType.Int).Value = line.Id;
                command.Parameters.Add("@SessionId", SqlDbType.Int).Value = sessionId;
                command.Parameters.Add("@Quantity", SqlDbType.Int).Value = quantity;
                command.Parameters.Add(Money("@Price", line.Price));
                command.Parameters.Add(Money("@Total", line.Price * quantity));
                command.Parameters.Add("@Note", SqlDbType.NVarChar, 255).Value = combo.Name;
                command.ExecuteNonQuery();
            }

            string statusWhere = hasOrderStatus ? " AND ISNULL(OrderStatus, N'Pending') <> N'Cancelled'" : string.Empty;
            using (var command = new SqlCommand($@"
                UPDATE gs SET ServiceCost=totals.Amount,TotalCost=gs.PlayCost+totals.Amount
                FROM dbo.GamingSession gs
                CROSS APPLY (SELECT ISNULL(SUM(TotalPrice), 0) AS Itemized FROM dbo.SessionService WHERE SessionId=gs.SessionId{statusWhere}) items
                CROSS APPLY (SELECT CASE WHEN gs.ServiceCost+@Charge>items.Itemized
                    THEN gs.ServiceCost+@Charge ELSE items.Itemized END AS Amount) totals
                WHERE gs.SessionId=@Id;", connection, transaction))
            {
                command.Parameters.Add("@Id", SqlDbType.Int).Value = sessionId;
                command.Parameters.Add(Money("@Charge", combo.Price * quantity));
                if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Unable to update session charges.");
            }
            transaction.Commit();
        }

        private static SqlParameter Money(string name, decimal value) =>
            new(name, SqlDbType.Decimal) { Precision = 18, Scale = 2, Value = value };
    }
}
