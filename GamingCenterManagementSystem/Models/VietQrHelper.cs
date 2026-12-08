using System;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using QRCoder;

namespace GamingCenterManagementSystem.Models
{
    /// <summary>
    /// Helper for generating VietQR (Napas247 / EMVCo) payload strings and dynamic QR bitmaps
    /// for member wallet top-ups and in-seat F&amp;B payments.
    /// </summary>
    public static class VietQrHelper
    {
        public const string DefaultBankBin = "970422"; // MBBank (Military Commercial Joint Stock Bank)
        public const string DefaultAccountNumber = "0868888888";
        public const string DefaultAccountName = "CYBER GAMING CENTER";

        public static string ActiveBankBin
        {
            get
            {
                string bin = CenterProfileService.Current.BankBin;
                return string.IsNullOrWhiteSpace(bin) ? DefaultBankBin : bin.Trim();
            }
        }

        public static string ActiveAccountNumber
        {
            get
            {
                string acct = CenterProfileService.Current.BankAccountNumber;
                return string.IsNullOrWhiteSpace(acct) ? DefaultAccountNumber : acct.Trim();
            }
        }

        public static string ActiveAccountName
        {
            get
            {
                string name = CenterProfileService.Current.BankAccountName;
                return string.IsNullOrWhiteSpace(name) ? DefaultAccountName : name.Trim();
            }
        }

        /// <summary>
        /// Builds standard Cyber Lounge top-up transfer syntax: "NAP &lt;STATION&gt; &lt;USERNAME&gt;"
        /// Example: "NAP PC02 TOWIE1206"
        /// </summary>
        public static string BuildTransferSyntax(string stationName, string username)
        {
            string cleanStation = NormalizeCode(stationName);
            string cleanUser = NormalizeCode(username);

            if (string.IsNullOrWhiteSpace(cleanStation))
                cleanStation = "PC";
            if (string.IsNullOrWhiteSpace(cleanUser))
                cleanUser = "GUEST";

            return $"NAP {cleanStation} {cleanUser}";
        }

        /// <summary>
        /// Builds transfer syntax for in-seat F&amp;B orders: "ORDER &lt;STATION&gt; #&lt;ORDER_ID&gt;"
        /// </summary>
        public static string BuildFnBOrderSyntax(string stationName, int orderId)
        {
            string cleanStation = NormalizeCode(stationName);
            if (string.IsNullOrWhiteSpace(cleanStation))
                cleanStation = "PC";

            return $"ORDER {cleanStation} #{orderId}";
        }

        /// <summary>
        /// Normalizes station/account codes (removes diacritics and special characters, uppercases).
        /// </summary>
        public static string NormalizeCode(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            string normalized = RemoveDiacritics(input.Trim()).ToUpperInvariant();
            // Allow ASCII letters, digits, and hyphens
            normalized = Regex.Replace(normalized, @"[^A-Z0-9\-]", "");
            return normalized;
        }

        private static string RemoveDiacritics(string text)
        {
            string normalizedString = text.Normalize(NormalizationForm.FormD);
            var stringBuilder = new StringBuilder(normalizedString.Length);

            foreach (char c in normalizedString)
            {
                var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
                if (unicodeCategory != UnicodeCategory.NonSpacingMark)
                {
                    stringBuilder.Append(c);
                }
            }

            return stringBuilder.ToString().Normalize(NormalizationForm.FormC).Replace("Đ", "D").Replace("đ", "d");
        }

        /// <summary>
        /// Encodes a TLV (Tag-Length-Value) segment per EMVCo specification (UTF-8 byte length).
        /// </summary>
        public static string FormatTlv(string tag, string value)
        {
            ArgumentNullException.ThrowIfNull(tag);
            ArgumentNullException.ThrowIfNull(value);
            int byteLength = Encoding.UTF8.GetByteCount(value);
            return $"{tag}{byteLength:D2}{value}";
        }

        /// <summary>
        /// Computes CRC16-CCITT checksum (poly 0x1021, init 0xFFFF) per EMVCo QR specification.
        /// </summary>
        public static string CalculateCrc16(string input)
        {
            ArgumentNullException.ThrowIfNull(input);

            int crc = 0xFFFF;
            byte[] bytes = Encoding.UTF8.GetBytes(input);

            foreach (byte b in bytes)
            {
                crc ^= (b << 8);
                for (int i = 0; i < 8; i++)
                {
                    if ((crc & 0x8000) != 0)
                        crc = ((crc << 1) ^ 0x1021) & 0xFFFF;
                    else
                        crc = (crc << 1) & 0xFFFF;
                }
            }

            return crc.ToString("X4");
        }

        /// <summary>
        /// Generates a complete VietQR EMVCo Napas247 payload string including CRC16 checksum.
        /// </summary>
        public static string GenerateNapas247Payload(
            string bankBin,
            string accountNumber,
            decimal amount,
            string transferContent)
        {
            if (string.IsNullOrWhiteSpace(bankBin))
                bankBin = ActiveBankBin;
            if (string.IsNullOrWhiteSpace(accountNumber))
                accountNumber = ActiveAccountNumber;
            if (string.IsNullOrWhiteSpace(transferContent))
                transferContent = "GAMING TOPUP";

            amount = Math.Max(0m, amount);

            string cleanContent = RemoveDiacritics(transferContent).Trim();
            // Sanitize to alphanumeric, spaces and hyphens for banking rails
            cleanContent = Regex.Replace(cleanContent, @"[^A-Za-z0-9\-\s#]", "");
            if (cleanContent.Length > 25)
                cleanContent = cleanContent.Substring(0, 25);

            var sb = new StringBuilder();

            // Tag 00: Payload Format Indicator ("01")
            sb.Append(FormatTlv("00", "01"));

            // Tag 01: Point of Initiation Method ("12" = Dynamic when amount > 0, "11" = Static)
            sb.Append(FormatTlv("01", amount > 0m ? "12" : "11"));

            // Tag 38: Merchant Account Information (Napas247)
            // Sub-tag 00: Napas GUID = "A000000727"
            // Sub-tag 01: Beneficiary Bank (sub 00: BIN, sub 01: AccountNumber)
            // Sub-tag 02: Service Code = "QRIBFTTA"
            string sub01Bank = FormatTlv("00", bankBin.Trim()) + FormatTlv("01", accountNumber.Trim());
            string tag38Value = FormatTlv("00", "A000000727")
                              + FormatTlv("01", sub01Bank)
                              + FormatTlv("02", "QRIBFTTA");
            sb.Append(FormatTlv("38", tag38Value));

            // Tag 53: Transaction Currency (VND = 704)
            sb.Append(FormatTlv("53", "704"));

            // Tag 54: Transaction Amount (if > 0)
            if (amount > 0m)
            {
                long integerAmount = (long)Math.Round(amount);
                sb.Append(FormatTlv("54", integerAmount.ToString(CultureInfo.InvariantCulture)));
            }

            // Tag 58: Country Code ("VN")
            sb.Append(FormatTlv("58", "VN"));

            // Tag 62: Additional Data Field Template (sub 08: transfer reference)
            string tag62Value = FormatTlv("08", cleanContent);
            sb.Append(FormatTlv("62", tag62Value));

            // Tag 63: CRC16 Checksum (computed over payload ending with "6304")
            sb.Append("6304");
            string payloadWithoutCrc = sb.ToString();
            string crc = CalculateCrc16(payloadWithoutCrc);

            return payloadWithoutCrc + crc;
        }

        /// <summary>
        /// Generates a quick wallet top-up payload: NAP &lt;STATION&gt; &lt;USERNAME&gt;
        /// </summary>
        public static string GenerateWalletTopUpPayload(
            string stationName,
            string username,
            decimal amount,
            string? bankBin = null,
            string? accountNumber = null)
        {
            string content = BuildTransferSyntax(stationName, username);
            return GenerateNapas247Payload(
                string.IsNullOrWhiteSpace(bankBin) ? ActiveBankBin : bankBin,
                string.IsNullOrWhiteSpace(accountNumber) ? ActiveAccountNumber : accountNumber,
                amount,
                content);
        }

        /// <summary>
        /// Generates a VietQR image URL for online preview.
        /// </summary>
        public static string GenerateVietQrUrl(
            string? bankBin,
            string? accountNumber,
            decimal amount,
            string transferContent,
            string? accountName = null)
        {
            if (string.IsNullOrWhiteSpace(bankBin)) bankBin = ActiveBankBin;
            if (string.IsNullOrWhiteSpace(accountNumber)) accountNumber = ActiveAccountNumber;
            if (string.IsNullOrWhiteSpace(accountName)) accountName = ActiveAccountName;
            long intAmount = (long)Math.Max(0, Math.Round(amount));
            string safeContent = Uri.EscapeDataString(transferContent ?? string.Empty);
            string safeName = Uri.EscapeDataString(accountName ?? string.Empty);

            return $"https://img.vietqr.io/image/{bankBin}-{accountNumber}-compact2.png?amount={intAmount}&addInfo={safeContent}&accountName={safeName}";
        }

        /// <summary>
        /// Generates a Bitmap image for a Napas247 QR code using QRCoder (for WinForms PictureBox display).
        /// </summary>
        public static Bitmap GenerateQrBitmap(string payload, int pixelsPerModule = 8)
        {
            if (string.IsNullOrWhiteSpace(payload))
                payload = "https://vietqr.io";

            using var qrGenerator = new QRCodeGenerator();
            using var qrCodeData = qrGenerator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);

            var matrix = qrCodeData.ModuleMatrix;
            int moduleCount = matrix.Count;
            int pixelSize = Math.Max(2, pixelsPerModule);
            int quietZone = 2; // Standard white quiet zone around QR code
            int totalModules = moduleCount + (quietZone * 2);
            int imageSize = totalModules * pixelSize;

            var bitmap = new Bitmap(imageSize, imageSize);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.White);
                using var brush = new SolidBrush(Color.Black);

                for (int y = 0; y < moduleCount; y++)
                {
                    for (int x = 0; x < moduleCount; x++)
                    {
                        if (matrix[y][x])
                        {
                            g.FillRectangle(
                                brush,
                                (x + quietZone) * pixelSize,
                                (y + quietZone) * pixelSize,
                                pixelSize,
                                pixelSize);
                        }
                    }
                }
            }

            return bitmap;
        }
    }
}
