using System.Drawing;
using System.Windows.Forms;

namespace GamingCenterManagementSystem
{
    partial class FormRevenueReport
    {
        private DateTimePicker from = null!, to = null!;
        private ComboBox shift = null!, combo = null!, food = null!, drink = null!, sessions = null!;
        private NumericUpDown quantity = null!;
        private Button refresh = null!, order = null!;
        private DataGridView revenue = null!;
        private Panel chart = null!;
        private Label totalKpi = null!, happyKpi = null!, normalKpi = null!;
        private Label deposits = null!, ingredients = null!, ruleLabel = null!;

        private void InitializeComponent()
        {
            Text = "F&B Combos & Shift Revenue";
            Size = new Size(1000, 700);
            MinimumSize = new Size(850, 600);
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Font = new Font("Segoe UI", 10);
            var tabs = new TabControl { Dock = DockStyle.Fill };
            var report = new TabPage("Shift Revenue");
            var bundles = new TabPage("Order F&B Combo") { AutoScroll = true };
            tabs.TabPages.AddRange(new[] { report, bundles });
            Controls.Add(tabs);
            var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10, 12, 10, 6), WrapContents = true, AutoScroll = true };
            from = new DateTimePicker { Value = System.DateTime.Today.AddDays(-7), Width = 170 };
            to = new DateTimePicker { Width = 170 };
            shift = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 175 };
            shift.Items.AddRange(new object[] { "All", "Happy Hours", "Standard Hours" });
            shift.SelectedIndex = 0;
            refresh = new Button { Text = "Filter / Refresh", AutoSize = true, Height = 28 };
            filters.Controls.AddRange(new Control[] {
                new Label { Text = "From Date:", AutoSize = true, Padding = new Padding(0, 5, 2, 0) }, from,
                new Label { Text = "To Date:", AutoSize = true, Padding = new Padding(8, 5, 2, 0) }, to,
                shift, refresh });
            revenue = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false };
            var cards = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1 };
            for (int i = 0; i < 4; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            Label Card() => new Label { Dock = DockStyle.Fill, BackColor = UiThemeHelper.SurfaceWhite,
                ForeColor = UiThemeHelper.TextPrimary, Padding = new Padding(12), Margin = new Padding(5),
                Font = new Font("Segoe UI", 10, FontStyle.Bold), Text = "Not loaded" };
            totalKpi = Card(); happyKpi = Card(); normalKpi = Card(); deposits = Card();
            cards.Controls.Add(totalKpi, 0, 0); cards.Controls.Add(happyKpi, 1, 0);
            cards.Controls.Add(normalKpi, 2, 0); cards.Controls.Add(deposits, 3, 0);
            chart = new Panel { Dock = DockStyle.Fill, BackColor = UiThemeHelper.SurfaceWhite };
            chart.Resize += (_, _) => chart.Invalidate();
            ruleLabel = new Label { Dock = DockStyle.Bottom, Height = 65,
                Text = "Session revenue is grouped by checkout time using the Happy Hours window configured in Center Settings.\nDeposits and bonus credits are tracked separately by top-up timestamp." };
            var reportLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 5, ColumnCount = 1, AutoScroll = true };
            reportLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            reportLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
            reportLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 185));
            reportLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            reportLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            reportLayout.Controls.Add(filters, 0, 0); reportLayout.Controls.Add(cards, 0, 1);
            reportLayout.Controls.Add(chart, 0, 2); reportLayout.Controls.Add(revenue, 0, 3);
            reportLayout.Controls.Add(ruleLabel, 0, 4);
            report.Controls.Add(reportLayout);
            var inputs = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
                WrapContents = false, AutoScroll = true, Padding = new Padding(16) };
            combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
            foreach (var option in ServiceComboManager.Combos) combo.Items.Add(option.Name);
            combo.SelectedIndex = 0;
            sessions = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
            food = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
            drink = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
            quantity = new NumericUpDown { Minimum = 1, Maximum = 100, Value = 1 };
            ingredients = new Label { Width = 740, Height = 65 };
            order = new Button { Text = "Add Combo to Session", AutoSize = true };
            var catalog = new DataGridView { Width = 740, Height = 120, ReadOnly = true, AllowUserToAddRows = false, AutoGenerateColumns = false,
                RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                DataSource = ServiceComboManager.Combos.Select(c => new { Combo = c.Name, Gia = c.Price }).ToList() };
            catalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Combo", HeaderText = "Combo" });
            catalog.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Gia", HeaderText = "Combo Price",
                DefaultCellStyle = new DataGridViewCellStyle { Format = "N0", Alignment = DataGridViewContentAlignment.MiddleRight } });
            inputs.Controls.Add(catalog);
            inputs.Controls.AddRange(new Control[] { new Label { Text = "Combo", AutoSize = true }, combo, ingredients,
                new Label { Text = "Active Session", AutoSize = true }, sessions,
                new Label { Text = "Food Item", AutoSize = true }, food, new Label { Text = "Beverage", AutoSize = true }, drink,
                new Label { Text = "Combo Quantity", AutoSize = true }, quantity, order });
            bundles.Controls.Add(inputs);
        }
    }
}
