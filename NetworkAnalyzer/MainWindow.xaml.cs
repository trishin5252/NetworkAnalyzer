#nullable disable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;

namespace NetworkAnalyzer
{
    public class HistoryItem
    {
        public string Type { get; set; }
        public string Data { get; set; }
        public string DisplayText { get; set; }
        public DateTime Timestamp { get; set; }
    }

    public partial class MainWindow : Window
    {
        private NetworkInterface _selectedInterface;
        private List<HistoryItem> _history = new List<HistoryItem>();

        public MainWindow()
        {
            InitializeComponent();
            LoadNetworkInterfaces();
        }

        private void LoadNetworkInterfaces()
        {
            lstInterfaces.Items.Clear();

            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();

                foreach (var ni in interfaces)
                {
                    if (ni.OperationalStatus == OperationalStatus.Up ||
                        ni.OperationalStatus == OperationalStatus.Dormant)
                    {
                        lstInterfaces.Items.Add(ni);
                    }
                }

                txtResults.Text = $"✅ Найдено {lstInterfaces.Items.Count} сетевых интерфейсов\n";
                AddToHistory("interfaces", "", $"Загружено интерфейсов: {lstInterfaces.Items.Count}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки интерфейсов: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void lstInterfaces_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstInterfaces.SelectedItem is NetworkInterface ni)
            {
                _selectedInterface = ni;
                DisplayInterfaceInfo(ni);
            }
        }

        private void DisplayInterfaceInfo(NetworkInterface ni)
        {
            txtResults.Clear(); // ✅ Очищаем перед выводом

            txtName.Text = ni.Name;
            txtDescription.Text = ni.Description;

            var ipProps = ni.GetIPProperties();
            string ipAddresses = "";
            string subnetMasks = "";

            foreach (var unicast in ipProps.UnicastAddresses)
            {
                if (unicast.Address.AddressFamily == AddressFamily.InterNetwork)
                {
                    ipAddresses += $"{unicast.Address}\n";
                    subnetMasks += $"{unicast.IPv4Mask}\n";
                }
            }

            txtIPAddress.Text = string.IsNullOrEmpty(ipAddresses) ? "Не назначен" : ipAddresses.Trim();
            txtSubnetMask.Text = string.IsNullOrEmpty(subnetMasks) ? "Не назначен" : subnetMasks.Trim();

            txtMACAddress.Text = GetMacAddress(ni);

            txtStatus.Text = $"{GetStatusText(ni.OperationalStatus)}\n" +
                           $"Тип: {GetInterfaceTypeText(ni.NetworkInterfaceType)}\n" +
                           $"Скорость: {FormatSpeed(ni.Speed)}";

            txtResults.Text = $"✅ Выбран интерфейс: {ni.Name}\n" +
                            $"📋 Описание: {ni.Description}\n" +
                            $"🔗 Тип: {ni.NetworkInterfaceType}\n" +
                            $"⚡ Скорость: {FormatSpeed(ni.Speed)}\n" +
                            $"📊 Статус: {ni.OperationalStatus}\n";

            AddToHistory("info", ni.Name, $"Инфо: {ni.Name}");
        }

        private string GetMacAddress(NetworkInterface ni)
        {
            PhysicalAddress mac = ni.GetPhysicalAddress();
            byte[] bytes = mac.GetAddressBytes();

            if (bytes.Length == 0) return "Недоступен";

            string[] hex = new string[bytes.Length];
            for (int i = 0; i < bytes.Length; i++)
            {
                hex[i] = bytes[i].ToString("X2");
            }

            return string.Join("-", hex);
        }

        private string GetStatusText(OperationalStatus status)
        {
            return status switch
            {
                OperationalStatus.Up => "🟢 Подключено",
                OperationalStatus.Down => "🔴 Отключено",
                OperationalStatus.Testing => "🟡 Тестирование",
                OperationalStatus.Unknown => "⚪ Неизвестно",
                OperationalStatus.Dormant => "🟠 Ожидание",
                OperationalStatus.NotPresent => "⚫ Не присутствует",
                OperationalStatus.LowerLayerDown => "🔵 Нижний уровень отключен",
                _ => status.ToString()
            };
        }

        private string GetInterfaceTypeText(NetworkInterfaceType type)
        {
            return type switch
            {
                NetworkInterfaceType.Ethernet => "Ethernet",
                NetworkInterfaceType.Wireless80211 => "Wi-Fi",
                NetworkInterfaceType.Loopback => "Loopback",
                NetworkInterfaceType.Tunnel => "Tunnel",
                _ => type.ToString()
            };
        }

        private string FormatSpeed(long speed)
        {
            if (speed <= 0) return "Неизвестно";

            if (speed >= 1_000_000_000)
                return $"{speed / 1_000_000_000} Гбит/с";
            else if (speed >= 1_000_000)
                return $"{speed / 1_000_000} Мбит/с";
            else if (speed >= 1_000)
                return $"{speed / 1_000} Кбит/с";
            else
                return $"{speed} бит/с";
        }

        private void btnRefresh_Click(object sender, RoutedEventArgs e)
        {
            txtResults.Clear(); // ✅ Очищаем
            LoadNetworkInterfaces();
        }

        private async void btnPing_Click(object sender, RoutedEventArgs e)
        {
            txtResults.Clear(); // ✅ Очищаем перед новым запросом!

            if (_selectedInterface == null)
            {
                MessageBox.Show("Выберите сетевой интерфейс!", "Внимание",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var ipProps = _selectedInterface.GetIPProperties();
            string targetIP = "";

            foreach (var unicast in ipProps.UnicastAddresses)
            {
                if (unicast.Address.AddressFamily == AddressFamily.InterNetwork)
                {
                    targetIP = unicast.Address.ToString();
                    break;
                }
            }

            if (string.IsNullOrEmpty(targetIP))
            {
                MessageBox.Show("IP-адрес не найден!", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            txtResults.Text = $"📡 Ping тест для {targetIP}:\n";
            AddToHistory("ping", targetIP, $"Ping: {targetIP}");

            try
            {
                using (Ping ping = new Ping())
                {
                    PingReply reply = await ping.SendPingAsync(targetIP, 3000);

                    txtResults.Text += $"Статус: {reply.Status}\n";
                    txtResults.Text += $"Время: {reply.RoundtripTime} мс\n";
                    txtResults.Text += $"TTL: {reply.Options?.Ttl ?? 0}\n";

                    if (reply.Status == IPStatus.Success)
                    {
                        txtResults.Text += "✅ Хост доступен!\n";
                    }
                    else
                    {
                        txtResults.Text += "❌ Хост недоступен!\n";
                    }
                }
            }
            catch (Exception ex)
            {
                txtResults.Text += $"❌ Ошибка: {ex.Message}\n";
            }
        }

        private void btnDNS_Click(object sender, RoutedEventArgs e)
        {
            txtResults.Clear(); // ✅ Очищаем перед новым запросом!

            if (_selectedInterface == null)
            {
                MessageBox.Show("Выберите сетевой интерфейс!", "Внимание",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var ipProps = _selectedInterface.GetIPProperties();

            txtResults.Text = $"🌍 DNS информация:\n";
            AddToHistory("dns", "", "DNS запрос");

            txtResults.Text += "DNS-серверы:\n";
            foreach (var dns in ipProps.DnsAddresses)
            {
                txtResults.Text += $"  • {dns}\n";
            }

            if (ipProps.DnsAddresses.Count == 0)
            {
                txtResults.Text += "  (не настроены)\n";
            }

            txtResults.Text += $"\nDNS-суффикс: {ipProps.DnsSuffix}\n";

            txtResults.Text += "\nШлюзы по умолчанию:\n";
            foreach (var gateway in ipProps.GatewayAddresses)
            {
                txtResults.Text += $"  • {gateway.Address}\n";
            }
        }

        private void btnAnalyzeURL_Click(object sender, RoutedEventArgs e)
        {
            txtResults.Clear(); // ✅ Очищаем перед новым запросом!

            string url = txtURL.Text.Trim();

            if (string.IsNullOrEmpty(url))
            {
                MessageBox.Show("Введите URL!", "Внимание",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                Uri uri = new Uri(url);

                txtURLResults.Text = $"🔗 Схема (протокол): {uri.Scheme}\n" +
                                   $"🌐 Хост: {uri.Host}\n" +
                                   $"🔌 Порт: {(uri.IsDefaultPort ? "По умолчанию" : uri.Port.ToString())}\n" +
                                   $"📁 Путь: {uri.AbsolutePath}\n" +
                                   $"❓ Параметры: {uri.Query}\n" +
                                   $"📌 Фрагмент: {uri.Fragment}\n" +
                                   $"📄 Полный путь: {uri.AbsoluteUri}\n";

                if (IPAddress.TryParse(uri.Host, out IPAddress ip))
                {
                    string addressType = GetAddressType(ip);
                    txtURLResults.Text += $"\n🏷️ Тип адреса: {addressType}\n";
                }

                txtResults.Text = $"✅ URL разобран: {uri.Host}\n";
                AddToHistory("url", url, $"URL: {uri.Host}");
            }
            catch (Exception ex)
            {
                txtURLResults.Text = $"❌ Ошибка парсинга URL: {ex.Message}\n";
                txtResults.Text = $"❌ Ошибка: {ex.Message}\n";
            }
        }

        private async void btnCheckWebsite_Click(object sender, RoutedEventArgs e)
        {
            txtResults.Clear(); // ✅ Очищаем перед новым запросом!

            string url = txtURL.Text.Trim();

            if (string.IsNullOrEmpty(url))
            {
                MessageBox.Show("Введите URL!", "Внимание",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!url.StartsWith("http://") && !url.StartsWith("https://"))
            {
                url = "https://" + url;
                txtURL.Text = url;
            }

            txtResults.Text = $"🌐 Проверка доступности: {url}\n";
            AddToHistory("check", url, $"Проверка: {url}");

            try
            {
                Uri uri = new Uri(url);

                using (HttpClientHandler handler = new HttpClientHandler())
                {
                    handler.AllowAutoRedirect = true;

                    using (HttpClient client = new HttpClient(handler))
                    {
                        client.Timeout = TimeSpan.FromSeconds(10);

                        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

                        HttpResponseMessage response = await client.GetAsync(uri);
                        stopwatch.Stop();

                        txtResults.Text += $"✅ Сайт ДОСТУПЕН!\n";
                        txtResults.Text += $"📊 Статус: {(int)response.StatusCode} {response.StatusCode}\n";
                        txtResults.Text += $"⏱️ Время ответа: {stopwatch.ElapsedMilliseconds} мс\n";
                        txtResults.Text += $"🔗 Фактический URL: {response.RequestMessage.RequestUri}\n";

                        if (response.Content.Headers.ContentType != null)
                        {
                            txtResults.Text += $"📄 Content-Type: {response.Content.Headers.ContentType.MediaType}\n";
                        }

                        if (response.Headers.Server.Any())
                        {
                            txtResults.Text += $"🖥️ Сервер: {string.Join(" ", response.Headers.Server.Select(s => s.Product))}\n";
                        }
                    }
                }
            }
            catch (System.Net.Http.HttpRequestException httpEx)
            {
                txtResults.Text += $"❌ Сайт НЕДОСТУПЕН!\n";
                txtResults.Text += $"   Ошибка: {httpEx.Message}\n";

                if (httpEx.InnerException != null)
                {
                    txtResults.Text += $"   Детали: {httpEx.InnerException.Message}\n";
                }
            }
            catch (Exception ex)
            {
                txtResults.Text += $"❌ Ошибка проверки: {ex.Message}\n";
            }
        }

        private void lstHistory_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstHistory.SelectedItem is HistoryItem historyItem)
            {
                lstHistory.SelectedItem = null;

                switch (historyItem.Type.ToLower())
                {
                    case "url":
                        txtURL.Text = historyItem.Data;
                        btnAnalyzeURL_Click(null, null);
                        break;

                    case "check":
                        txtURL.Text = historyItem.Data;
                        btnCheckWebsite_Click(null, null);
                        break;

                    case "ping":
                        PerformPingAsync(historyItem.Data);
                        break;

                    case "dns":
                        if (_selectedInterface != null)
                        {
                            btnDNS_Click(null, null);
                        }
                        else
                        {
                            MessageBox.Show("Сначала выберите сетевой интерфейс!", "Внимание",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                        }
                        break;

                    case "interfaces":
                        btnRefresh_Click(null, null);
                        break;
                }
            }
        }

        private async void PerformPingAsync(string targetIP)
        {
            txtResults.Clear(); // ✅ Очищаем
            txtResults.Text = $"📡 Повторный ping: {targetIP}\n";

            try
            {
                using (Ping ping = new Ping())
                {
                    PingReply reply = await ping.SendPingAsync(targetIP, 3000);

                    txtResults.Text += $"Статус: {reply.Status}\n";
                    txtResults.Text += $"Время: {reply.RoundtripTime} мс\n";
                    txtResults.Text += $"TTL: {reply.Options?.Ttl ?? 0}\n";

                    if (reply.Status == IPStatus.Success)
                    {
                        txtResults.Text += "✅ Хост доступен!\n";
                    }
                    else
                    {
                        txtResults.Text += "❌ Хост недоступен!\n";
                    }
                }
            }
            catch (Exception ex)
            {
                txtResults.Text += $"❌ Ошибка: {ex.Message}\n";
            }
        }

        private string GetAddressType(IPAddress ip)
        {
            if (IPAddress.IsLoopback(ip))
                return "🔄 Loopback (локальная петля)";

            if (ip.IsIPv6LinkLocal || IsIPv4LinkLocal(ip))
                return "🔗 Link-Local (локальная сеть)";

            if (IsPrivateIP(ip))
                return "🏠 Частный (локальная сеть)";

            return "🌍 Публичный (интернет)";
        }

        private bool IsIPv4LinkLocal(IPAddress ip)
        {
            byte[] bytes = ip.GetAddressBytes();
            return ip.AddressFamily == AddressFamily.InterNetwork &&
                   bytes[0] == 169 && bytes[1] == 254;
        }

        private bool IsPrivateIP(IPAddress ip)
        {
            byte[] bytes = ip.GetAddressBytes();

            if (bytes[0] == 10) return true;
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return true;
            if (bytes[0] == 192 && bytes[1] == 168) return true;

            return false;
        }

        private void AddToHistory(string type, string data, string displayText)
        {
            var historyItem = new HistoryItem
            {
                Type = type,
                Data = data,
                DisplayText = $"[{DateTime.Now:HH:mm:ss}] {displayText}",
                Timestamp = DateTime.Now
            };

            _history.Insert(0, historyItem);

            if (_history.Count > 50)
            {
                _history.RemoveAt(_history.Count - 1);
            }

            lstHistory.Items.Clear();
            foreach (var h in _history)
            {
                lstHistory.Items.Add(h);
            }
        }
    }
}