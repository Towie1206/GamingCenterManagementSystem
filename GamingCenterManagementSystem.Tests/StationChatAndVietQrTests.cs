using System;
using System.Drawing;
using System.Linq;
using GamingCenterManagementSystem.Models;
using Xunit;

namespace GamingCenterManagementSystem.Tests
{
    public class StationChatAndVietQrTests
    {
        public StationChatAndVietQrTests()
        {
            StationChatService.Clear();
        }

        // =========================================================================
        // 1. CHAT MESSAGE TESTS
        // =========================================================================

        [Fact]
        public void ChatMessage_DefaultConstructor_IncrementsMessageIdAndSetsDefaults()
        {
            StationChatService.Clear();
            var msg1 = new ChatMessage();
            var msg2 = new ChatMessage();

            Assert.True(msg2.MessageId > msg1.MessageId);
            Assert.Equal("Member", msg1.SenderRole);
            Assert.False(msg1.IsReadByStaff);
            Assert.False(msg1.IsReadByMember);
        }

        [Fact]
        public void ChatMessage_ParameterizedConstructor_ValidatesStationIdAndMessageText()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new ChatMessage(0, "PC-01", "Member", "gamer01", "Gamer 1", "Xin chào"));

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new ChatMessage(-5, "PC-01", "Member", "gamer01", "Gamer 1", "Xin chào"));

            Assert.Throws<ArgumentException>(() =>
                new ChatMessage(1, "PC-01", "Member", "gamer01", "Gamer 1", ""));

            Assert.Throws<ArgumentException>(() =>
                new ChatMessage(1, "PC-01", "Member", "gamer01", "Gamer 1", "   \t\n  "));
        }

        [Fact]
        public void ChatMessage_MemberRole_SetsProperReadFlagsAndHeader()
        {
            var msg = new ChatMessage(2, "PC-02", "Member", "gamer02", "Gamer Hai", "Nạp 50k ví", "Deposit");

            Assert.True(msg.IsSentByMember);
            Assert.False(msg.IsSentByStaff);
            Assert.True(msg.IsReadByMember);
            Assert.False(msg.IsReadByStaff);
            Assert.Equal("Deposit", msg.QuickTag);
            Assert.Contains("PC-02", msg.GetDisplayHeader());
            Assert.Contains("Gamer Hai", msg.GetDisplayHeader());
        }

        [Fact]
        public void ChatMessage_StaffRole_SetsProperReadFlagsAndHeader()
        {
            var msg = new ChatMessage(2, "PC-02", "Staff", "staff01", "Thu Ngân Ly", "Đã nạp tiền thành công nhé");

            Assert.True(msg.IsSentByStaff);
            Assert.False(msg.IsSentByMember);
            Assert.True(msg.IsReadByStaff);
            Assert.False(msg.IsReadByMember);
            Assert.Contains("Cashier - Thu Ngân Ly", msg.GetDisplayHeader());
        }

        // =========================================================================
        // 2. STATION CHAT SERVICE TESTS
        // =========================================================================

        [Fact]
        public void StationChatService_SendMessage_TriggersEventsAndStoresMessage()
        {
            ChatMessage? receivedMsg = null;
            int eventStationId = 0;

            Action<ChatMessage> msgHandler = m => receivedMsg = m;
            Action<int> unreadHandler = s => eventStationId = s;

            StationChatService.OnMessageSent += msgHandler;
            StationChatService.OnUnreadCountChanged += unreadHandler;

            try
            {
                var sent = StationChatService.SendMessage(
                    stationId: 5,
                    stationName: "PC-05",
                    senderRole: "Member",
                    senderUsername: "player05",
                    senderDisplayName: "Nguyễn Văn B",
                    messageText: "Xin thêm nước lọc/đá",
                    quickTag: "Water");

                Assert.NotNull(receivedMsg);
                Assert.Equal(sent.MessageId, receivedMsg.MessageId);
                Assert.Equal(5, eventStationId);
                Assert.Equal("Xin thêm nước lọc/đá", receivedMsg.MessageText);

                var history = StationChatService.GetMessages(5);
                Assert.Single(history);
                Assert.Equal(sent.MessageId, history[0].MessageId);
            }
            finally
            {
                StationChatService.OnMessageSent -= msgHandler;
                StationChatService.OnUnreadCountChanged -= unreadHandler;
            }
        }

        [Fact]
        public void StationChatService_UnreadCountsAndMarkAsRead_WorkAccurately()
        {
            // Station 1: 2 unread messages from member
            StationChatService.SendMessage(1, "PC-01", "Member", "u1", "User 1", "Tin nhắn 1");
            StationChatService.SendMessage(1, "PC-01", "Member", "u1", "User 1", "Tin nhắn 2");

            // Station 2: 1 unread message from member
            StationChatService.SendMessage(2, "PC-02", "Member", "u2", "User 2", "Kẹt phím/chuột");

            // Station 2: 1 unread message from staff to member
            StationChatService.SendMessage(2, "PC-02", "Staff", "staff01", "Thu Ngân", "Kỹ thuật đang đến hỗ trợ");

            // Check staff unread count
            Assert.Equal(3, StationChatService.GetUnreadCountForStaff());
            Assert.Equal(2, StationChatService.GetUnreadCountForStaff(1));
            Assert.Equal(1, StationChatService.GetUnreadCountForStaff(2));

            // Check station unread count for member
            Assert.Equal(0, StationChatService.GetUnreadCountForStation(1));
            Assert.Equal(1, StationChatService.GetUnreadCountForStation(2));

            // Staff reads Station 1
            int markedForStaff = StationChatService.MarkAsReadByStaff(1);
            Assert.Equal(2, markedForStaff);
            Assert.Equal(0, StationChatService.GetUnreadCountForStaff(1));
            Assert.Equal(1, StationChatService.GetUnreadCountForStaff());

            // Member reads Station 2
            int markedForMember = StationChatService.MarkAsReadByMember(2);
            Assert.Equal(1, markedForMember);
            Assert.Equal(0, StationChatService.GetUnreadCountForStation(2));
        }

        [Fact]
        public void StationChatService_GetActiveChatStations_ReturnsOrderedStations()
        {
            StationChatService.SendMessage(3, "PC-03", "Member", "u3", "User 3", "Msg A");
            StationChatService.SendMessage(7, "PC-07", "Member", "u7", "User 7", "Msg B");
            StationChatService.SendMessage(3, "PC-03", "Staff", "staff", "Thu Ngân", "Msg C");

            var active = StationChatService.GetActiveChatStations();
            Assert.Equal(2, active.Count);
            Assert.Equal(3, active[0]); // Station 3 had latest message
            Assert.Equal(7, active[1]);
        }

        [Fact]
        public void StationChatService_QuickTemplates_ContainExpectedPresets()
        {
            Assert.Contains("Extra water / ice please", StationChatService.MemberQuickTemplates);
            Assert.Contains("Top up 50K wallet", StationChatService.MemberQuickTemplates);
            Assert.Contains("Keyboard / mouse issue", StationChatService.MemberQuickTemplates);
            Assert.Contains("Adjust air conditioning", StationChatService.MemberQuickTemplates);
            Assert.Contains("How long for my food order?", StationChatService.MemberQuickTemplates);

            Assert.Contains("Staff is on the way", StationChatService.StaffQuickTemplates);
            Assert.Contains("Wallet top-up completed", StationChatService.StaffQuickTemplates);
            Assert.Contains("Tech support is coming", StationChatService.StaffQuickTemplates);
            Assert.Contains("Kitchen preparing, ~2 mins", StationChatService.StaffQuickTemplates);
        }

        // =========================================================================
        // 3. VIETQR HELPER TESTS
        // =========================================================================

        [Fact]
        public void VietQrHelper_BuildTransferSyntax_AdheresToCyberLoungeFormat()
        {
            string syntax1 = VietQrHelper.BuildTransferSyntax("PC-02", "Towie1206");
            Assert.Equal("NAP PC-02 TOWIE1206", syntax1);

            string syntax2 = VietQrHelper.BuildTransferSyntax("Máy VIP 01", "nguyễn công bằng");
            Assert.Equal("NAP MAYVIP01 NGUYENCONGBANG", syntax2);

            string syntax3 = VietQrHelper.BuildTransferSyntax("", "");
            Assert.Equal("NAP PC GUEST", syntax3);
        }

        [Fact]
        public void VietQrHelper_BuildFnBOrderSyntax_GeneratesCorrectFormat()
        {
            string syntax = VietQrHelper.BuildFnBOrderSyntax("PC-05", 142);
            Assert.Equal("ORDER PC-05 #142", syntax);
        }

        [Fact]
        public void VietQrHelper_FormatTlv_FormatsTwoDigitLength()
        {
            Assert.Equal("000201", VietQrHelper.FormatTlv("00", "01"));
            Assert.Equal("5303704", VietQrHelper.FormatTlv("53", "704"));
            Assert.Equal("5802VN", VietQrHelper.FormatTlv("58", "VN"));
        }

        [Fact]
        public void VietQrHelper_CalculateCrc16_ProducesFourHexDigits()
        {
            string crc = VietQrHelper.CalculateCrc16("0002010102126304");
            Assert.Equal(4, crc.Length);
            Assert.Matches("^[0-9A-F]{4}$", crc);
        }

        [Fact]
        public void VietQrHelper_GenerateNapas247Payload_ContainsStandardTags()
        {
            string payload = VietQrHelper.GenerateNapas247Payload("970422", "0868888888", 50000m, "NAP PC02 BANGNC");

            Assert.StartsWith("000201", payload); // Tag 00
            Assert.Contains("010212", payload);   // Tag 01 Dynamic
            Assert.Contains("A000000727", payload); // Napas GUID
            Assert.Contains("QRIBFTTA", payload);   // Napas Service
            Assert.Contains("970422", payload);     // MB Bank BIN
            Assert.Contains("0868888888", payload); // Account number
            Assert.Contains("5303704", payload);    // Currency VND
            Assert.Contains("540550000", payload);  // 50,000 VND
            Assert.Contains("5802VN", payload);     // Country VN
            Assert.Contains("NAP PC02 BANGNC", payload); // Transfer Content
            Assert.Contains("6304", payload);       // Tag 63 Checksum

            // Verify CRC integrity
            string payloadWithoutCrc = payload.Substring(0, payload.Length - 4);
            string crc = payload.Substring(payload.Length - 4);
            string calculatedCrc = VietQrHelper.CalculateCrc16(payloadWithoutCrc);
            Assert.Equal(calculatedCrc, crc);
        }

        [Fact]
        public void VietQrHelper_GenerateWalletTopUpPayload_EmbedsNapSyntax()
        {
            string payload = VietQrHelper.GenerateWalletTopUpPayload("PC-02", "towie1206", 100000m);
            Assert.Contains("NAP PC-02 TOWIE1206", payload);
            Assert.Contains("5406100000", payload);
        }

        [Fact]
        public void VietQrHelper_GenerateQrBitmap_ProducesValidBitmapImage()
        {
            string payload = VietQrHelper.GenerateWalletTopUpPayload("PC-02", "bangnc", 50000m);
            using (var bmp = VietQrHelper.GenerateQrBitmap(payload, pixelsPerModule: 4))
            {
                Assert.NotNull(bmp);
                Assert.True(bmp.Width > 50);
                Assert.True(bmp.Height > 50);
                Assert.Equal(bmp.Width, bmp.Height);

                // Check pixel color: top-left quiet zone pixel must be white
                Color cornerColor = bmp.GetPixel(0, 0);
                Assert.Equal(255, cornerColor.R);
                Assert.Equal(255, cornerColor.G);
                Assert.Equal(255, cornerColor.B);
            }
        }

        // =========================================================================
        // 4. UI INTEGRATION TESTS (STA THREAD)
        // =========================================================================

        private static void RunOnSTA(Action action)
        {
            Exception? ex = null;
            var thread = new System.Threading.Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception e)
                {
                    ex = e;
                }
            });
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (ex != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex).Throw();
            }
        }

        [Fact]
        public void FormClientDashboard_HardwareSpecsAndNetworkLatencyHud_RendersExpectedHardwareString()
        {
            RunOnSTA(() =>
            {
                CurrentUserSession.SetSession(2, "gamer01", "Member", "Nguyễn Văn A", 100000m, "Gold");
                using var dashboard = new FormClientDashboard(new DAL.DBStation(), new DAL.DBBilling(), new DAL.DBUser(), stationId: 2)
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                };
                dashboard.Show();
                System.Windows.Forms.Application.DoEvents();

                dashboard.UpdateRealtimeHud();

                // Initial verify matching exact prompt specs
                Assert.Contains("i7-14700K | 32GB DDR5 | RTX 4070 Ti | 240Hz Fast-IPS", dashboard.HardwareLatencyText);
                Assert.Contains("Ping 12ms (Stable)", dashboard.HardwareLatencyText);

                // Simulate latency change
                dashboard.NetworkPingMs = 85;
                dashboard.UpdateRealtimeHud();
                Assert.Contains("Ping 85ms (High)", dashboard.HardwareLatencyText);

                dashboard.NetworkPingMs = 45;
                dashboard.UpdateRealtimeHud();
                Assert.Contains("Ping 45ms (Moderate)", dashboard.HardwareLatencyText);

                CurrentUserSession.Clear();
            });
        }

        [Fact]
        public void FormClientDashboard_LiveChatTab_QuickChips_SendMessagesAndCreateBubbles()
        {
            RunOnSTA(() =>
            {
                CurrentUserSession.SetSession(2, "gamer01", "Member", "Nguyễn Văn A", 100000m, "Standard");
                using var dashboard = new FormClientDashboard(new DAL.DBStation(), new DAL.DBBilling(), new DAL.DBUser(), stationId: 3)
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                };
                dashboard.Show();
                System.Windows.Forms.Application.DoEvents();

                dashboard.SwitchToChatTab();
                System.Windows.Forms.Application.DoEvents();

                int stId = dashboard.CurrentStation?.StationId ?? 3;

                // Test quick chip 1: Water
                dashboard.btnChipWater.PerformClick();
                System.Windows.Forms.Application.DoEvents();
                var messages = StationChatService.GetMessages(stId);
                Assert.Contains(messages, m => m.MessageText == "Request water / ice" && m.QuickTag == "Water");

                // Test quick chip 2: Hardware
                dashboard.btnChipHardware.PerformClick();
                System.Windows.Forms.Application.DoEvents();
                messages = StationChatService.GetMessages(stId);
                Assert.Contains(messages, m => m.MessageText == "Keyboard / mouse issue" && m.QuickTag == "Hardware");

                // Test quick chip 3: Food
                dashboard.btnChipFood.PerformClick();
                System.Windows.Forms.Application.DoEvents();
                messages = StationChatService.GetMessages(stId);
                Assert.Contains(messages, m => m.MessageText == "How long until my food order arrives?" && m.QuickTag == "Food");

                // Verify UI bubbles count
                Assert.Equal(3, dashboard.ClientChatMessageCount);

                CurrentUserSession.Clear();
            });
        }

        [Fact]
        public void FormClientDashboard_LiveChatTab_TypingInputWithEnter_SendsMessage()
        {
            RunOnSTA(() =>
            {
                CurrentUserSession.SetSession(2, "gamer01", "Member", "Nguyễn Văn A", 50000m, "Standard");
                using var dashboard = new FormClientDashboard(new DAL.DBStation(), new DAL.DBBilling(), new DAL.DBUser(), stationId: 1)
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                };
                dashboard.Show();
                System.Windows.Forms.Application.DoEvents();

                dashboard.SwitchToChatTab();
                System.Windows.Forms.Application.DoEvents();

                int stId = dashboard.CurrentStation?.StationId ?? 1;

                dashboard.txtClientChatMessage.Text = "Em muốn hỏi mật khẩu wifi phòng máy ạ";
                dashboard.SendClientTypedMessage();
                System.Windows.Forms.Application.DoEvents();

                var messages = StationChatService.GetMessages(stId);
                Assert.Contains(messages, m => m.MessageText == "Em muốn hỏi mật khẩu wifi phòng máy ạ");
                Assert.Equal(string.Empty, dashboard.txtClientChatMessage.Text);

                CurrentUserSession.Clear();
            });
        }

        [Fact]
        public void FormClientDashboard_UnreadBadgeUpdates_WhenStaffRepliesAndMemberIsNotOnTab()
        {
            RunOnSTA(() =>
            {
                CurrentUserSession.SetSession(2, "gamer01", "Member", "Nguyễn Văn A", 50000m, "Standard");
                using var dashboard = new FormClientDashboard(new DAL.DBStation(), new DAL.DBBilling(), new DAL.DBUser(), stationId: 4)
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                };
                dashboard.Show();
                System.Windows.Forms.Application.DoEvents();

                int stId = dashboard.CurrentStation?.StationId ?? 4;

                // Send member message
                dashboard.SendClientChatMessage("Bao lâu nữa có đồ ăn ạ?", "Food");
                System.Windows.Forms.Application.DoEvents();

                // Staff replies
                StationChatService.SendMessage(stId, "PC-04", "Staff", "staff01", "Thu Ngân Ly", "Bếp đang làm đồ, đợi 2 phút nhé", "Kitchen");
                System.Windows.Forms.Application.DoEvents();

                // Member is currently on tab 0 (Game Hub)
                Assert.True(dashboard.tabMain.SelectedIndex != 2);
                Assert.Equal(1, StationChatService.GetUnreadCountForStation(stId));
                Assert.Contains("(1)", dashboard.tabChat.Text);

                // Member switches to tabChat
                dashboard.SwitchToChatTab();
                System.Windows.Forms.Application.DoEvents();
                Assert.Equal(0, StationChatService.GetUnreadCountForStation(stId));
                Assert.Equal("SUPPORT & DESK CHAT", dashboard.tabChat.Text);

                CurrentUserSession.Clear();
            });
        }

        [Fact]
        public void FormClientDashboard_VietQrDrawer_GeneratesValidQrAndCorrectNapSyntax()
        {
            RunOnSTA(() =>
            {
                CurrentUserSession.SetSession(2, "towie1206", "Member", "Nguyễn Công Bằng", 50000m, "Gold");
                using var dashboard = new FormClientDashboard(new DAL.DBStation(), new DAL.DBBilling(), new DAL.DBUser(), stationId: 2)
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                };
                dashboard.Show();
                System.Windows.Forms.Application.DoEvents();

                dashboard.RefreshVietQrDrawer(50000m);

                Assert.NotNull(dashboard.picDrawerQr.Image);
                Assert.Contains("NAP", dashboard.lblDrawerSyntax.Text);
                Assert.Contains("50,000", dashboard.lblDrawerSyntax.Text);

                dashboard.SwitchToChatTab();
                System.Windows.Forms.Application.DoEvents();

                dashboard.btnOpenVietQrTopUp.PerformClick();
                System.Windows.Forms.Application.DoEvents();
                Assert.True(dashboard.pnlVietQrDrawer.Visible);

                dashboard.btnCloseDrawer.PerformClick();
                System.Windows.Forms.Application.DoEvents();
                Assert.False(dashboard.pnlVietQrDrawer.Visible);

                CurrentUserSession.Clear();
            });
        }

        [Fact]
        public void FormCashierChatHub_StationSelect_LoadsHistoryAndMarksRead()
        {
            RunOnSTA(() =>
            {
                StationChatService.SendMessage(1, "PC-01", "Member", "gamer01", "Gamer 1", "Tin nhắn 1");
                StationChatService.SendMessage(2, "PC-02", "Member", "gamer02", "Gamer 2", "Tin nhắn 2");

                CurrentUserSession.SetSession(5, "staff01", "Staff", "Nhân Viên Quầy");
                using var hub = new FormCashierChatHub(new DAL.DBStation(), initialStationId: 2)
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                };
                hub.Show();
                System.Windows.Forms.Application.DoEvents();

                Assert.Equal(2, hub.SelectedStationId);
                // Station 2 unread should be cleared by opening
                Assert.Equal(0, StationChatService.GetUnreadCountForStaff(2));
                // Station 1 unread remains 1
                Assert.Equal(1, StationChatService.GetUnreadCountForStaff(1));

                // Switch to Station 1
                hub.SelectStation(1);
                System.Windows.Forms.Application.DoEvents();
                Assert.Equal(1, hub.SelectedStationId);
                Assert.Equal(0, StationChatService.GetUnreadCountForStaff(1));

                CurrentUserSession.Clear();
            });
        }

        [Fact]
        public void FormCashierChatHub_CashierQuickReplyButtons_SendExpectedMessages()
        {
            RunOnSTA(() =>
            {
                CurrentUserSession.SetSession(5, "staff01", "Staff", "Thu Ngân Linh");
                using var hub = new FormCashierChatHub(new DAL.DBStation(), initialStationId: 1)
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                };
                hub.Show();
                System.Windows.Forms.Application.DoEvents();

                hub.btnQuickBring.PerformClick();
                System.Windows.Forms.Application.DoEvents();
                hub.btnQuickDeposit.PerformClick();
                System.Windows.Forms.Application.DoEvents();
                hub.btnQuickTech.PerformClick();
                System.Windows.Forms.Application.DoEvents();
                hub.btnQuickKitchen.PerformClick();
                System.Windows.Forms.Application.DoEvents();

                var messages = StationChatService.GetMessages(1);
                Assert.Equal(4, messages.Count);
                Assert.Equal("Staff is on the way", messages[0].MessageText);
                Assert.Equal("Wallet top-up completed", messages[1].MessageText);
                Assert.Equal("Tech support is coming", messages[2].MessageText);
                Assert.Equal("Kitchen preparing, ~2 mins", messages[3].MessageText);

                CurrentUserSession.Clear();
            });
        }

        [Fact]
        public void Form1_ChatHubButton_And_RolePermissions()
        {
            RunOnSTA(() =>
            {
                // Admin role
                CurrentUserSession.SetSession(1, "admin", "Admin", "Quản Lý");
                using (var form1 = new Form1
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                })
                {
                    form1.Show();
                    System.Windows.Forms.Application.DoEvents();
                    form1.ApplyRolePermissions();
                    Assert.True(form1.btnChatHub.Enabled);
                    Assert.True(form1.btnChatStation.Enabled);

                    using var hub = form1.OpenChatHub(1);
                    Assert.NotNull(hub);
                    Assert.Equal(1, hub.SelectedStationId);
                }

                // Staff role
                CurrentUserSession.SetSession(5, "staff01", "Staff", "Nhân Viên");
                using (var form1Staff = new Form1
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                })
                {
                    form1Staff.Show();
                    System.Windows.Forms.Application.DoEvents();
                    form1Staff.ApplyRolePermissions();
                    Assert.True(form1Staff.btnChatHub.Enabled);
                    Assert.True(form1Staff.btnChatStation.Enabled);
                }

                // Member role
                CurrentUserSession.SetSession(2, "gamer01", "Member", "Hội Viên");
                using (var form1Member = new Form1
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                })
                {
                    form1Member.Show();
                    System.Windows.Forms.Application.DoEvents();
                    form1Member.ApplyRolePermissions();
                    Assert.False(form1Member.btnChatHub.Enabled);
                    Assert.False(form1Member.btnChatStation.Enabled);
                }

                CurrentUserSession.Clear();
            });
        }

        // =========================================================================
        // 5. HARDENED ROUND 2 TESTS: UTF-8 BYTE LENGTH, REUSE, CONCURRENCY & DROPDOWN SYNC
        // =========================================================================

        [Fact]
        public void VietQrHelper_FormatTlv_CalculatesByteLength_ForUtf8()
        {
            // "Cà phê sữa": 10 chars, but in UTF-8:
            // C (1) + à (2) + ' ' (1) + p (1) + h (1) + ê (2) + ' ' (1) + s (1) + ữ (2) + a (1) = 13 bytes (or 14 depending on composed/decomposed)
            string text = "Cà phê sữa";
            int expectedBytes = System.Text.Encoding.UTF8.GetByteCount(text);
            string tlv = VietQrHelper.FormatTlv("08", text);

            Assert.StartsWith($"08{expectedBytes:D2}", tlv);
            Assert.EndsWith(text, tlv);
        }

        [Fact]
        public void ChatMessage_SenderRole_AdminAndCashier_RecognizedAsStaff()
        {
            var adminMsg = new ChatMessage(1, "PC-01", "Admin", "admin", "Nguyễn Sếp", "Xin chào hội viên");
            Assert.True(adminMsg.IsSentByStaff);
            Assert.False(adminMsg.IsSentByMember);
            Assert.True(adminMsg.IsReadByStaff);
            Assert.False(adminMsg.IsReadByMember);
            Assert.Contains("Manager - Nguyễn Sếp", adminMsg.GetDisplayHeader());

            var cashierMsg = new ChatMessage(1, "PC-01", "Cashier", "cashier01", "Ly Thu Ngân", "Đã nhận tiền mặt");
            Assert.True(cashierMsg.IsSentByStaff);
            Assert.False(cashierMsg.IsSentByMember);
            Assert.Contains("Cashier - Ly Thu Ngân", cashierMsg.GetDisplayHeader());
        }

        [Fact]
        public void FormCashierChatHub_DropdownUnreadCounts_UpdateOnIncomingMessage_AndClearOnSelect()
        {
            RunOnSTA(() =>
            {
                CurrentUserSession.SetSession(1, "staff01", "Staff", "Nhân Viên Quầy");
                using var hub = new FormCashierChatHub(new DAL.DBStation(), initialStationId: 1)
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                };
                hub.Show();
                System.Windows.Forms.Application.DoEvents();

                Assert.Equal(1, hub.SelectedStationId);

                // Simulate Station 2 sending a message
                StationChatService.SendMessage(2, "PC-02", "Member", "player02", "Player Two", "Em cần gọi nước ạ");
                System.Windows.Forms.Application.DoEvents();

                // Dropdown item for Station 2 must show unread count > 0
                var itemSt2 = hub.cboStation.Items.Cast<FormCashierChatHub.StationComboItem>().FirstOrDefault(i => i.StationId == 2);
                Assert.NotNull(itemSt2);
                Assert.Equal(1, itemSt2.UnreadCount);
                Assert.Contains("1 new", itemSt2.ToString());

                // Now cashier selects Station 2
                hub.SelectStation(2);
                System.Windows.Forms.Application.DoEvents();

                // Now unread for Station 2 should be cleared to 0
                Assert.Equal(2, hub.SelectedStationId);
                Assert.Equal(0, itemSt2.UnreadCount);
                Assert.DoesNotContain("new", itemSt2.ToString());

                CurrentUserSession.Clear();
            });
        }

        [Fact]
        public void FormCashierChatHub_ResolveMemberUsername_FindsActiveUserOrChatSender()
        {
            StationChatService.SendMessage(4, "PC-04", "Member", "Towie1206", "Nguyễn Công Bằng", "Nạp 100k giúp em");

            using var hub = new FormCashierChatHub(new DAL.DBStation(), initialStationId: 4)
            {
                ShowInTaskbar = false,
                StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                Location = new Point(-2000, -2000)
            };

            string user = hub.ResolveMemberUsernameForStation(4);
            Assert.Equal("Towie1206", user);
        }

        [Fact]
        public void Form1_OpenChatHub_ReusesExistingActiveInstance()
        {
            RunOnSTA(() =>
            {
                CurrentUserSession.SetSession(1, "admin", "Admin", "Quản Lý");
                using var form1 = new Form1
                {
                    ShowInTaskbar = false,
                    StartPosition = System.Windows.Forms.FormStartPosition.Manual,
                    Location = new Point(-2000, -2000)
                };
                form1.Show();
                System.Windows.Forms.Application.DoEvents();

                var hub1 = form1.OpenChatHub(1);
                Assert.NotNull(hub1);
                Assert.Equal(1, hub1.SelectedStationId);

                var hub2 = form1.OpenChatHub(2);
                // Must be the same instance, updated to station 2
                Assert.Same(hub1, hub2);
                Assert.Equal(2, hub1.SelectedStationId);

                hub1.Close();
                hub1.Dispose();
                CurrentUserSession.Clear();
            });
        }

        [Fact]
        public void StationChatService_HighConcurrencyFlooding_RemainsThreadSafe()
        {
            StationChatService.Clear();
            int threadCount = 8;
            int messagesPerThread = 25;
            var countdown = new System.Threading.CountdownEvent(threadCount);

            for (int i = 0; i < threadCount; i++)
            {
                int stationId = (i % 4) + 1;
                string threadName = $"Worker-{i}";
                System.Threading.ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        for (int j = 0; j < messagesPerThread; j++)
                        {
                            StationChatService.SendMessage(
                                stationId: stationId,
                                stationName: $"PC-{stationId:D2}",
                                senderRole: (j % 2 == 0) ? "Member" : "Staff",
                                senderUsername: $"user_{threadName}",
                                senderDisplayName: $"User {threadName}",
                                messageText: $"Concurreny message #{j} from {threadName}");
                        }
                    }
                    finally
                    {
                        countdown.Signal();
                    }
                });
            }

            bool completed = countdown.Wait(TimeSpan.FromSeconds(10));
            Assert.True(completed, "High concurrency message flooding timed out.");

            var all = StationChatService.GetAllMessages();
            Assert.Equal(threadCount * messagesPerThread, all.Count);

            // Message IDs must all be strictly unique
            var distinctIds = all.Select(m => m.MessageId).Distinct().Count();
            Assert.Equal(all.Count, distinctIds);
        }
    }
}
