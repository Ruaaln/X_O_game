using System;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace TicTacToeClient
{
    public partial class MainWindow : Window
    {
        private TcpClient _client;
        private NetworkStream _stream;
        private string _myMark;

        public MainWindow()
        {
            InitializeComponent();
            this.Title = "Tic-Tac-Toe Client";
        }

        private async void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            ConnectButton.IsEnabled = false;
            StatusTextBlock.Text = "Serverə qoşulur...";

            string ip = IpAddressTextBox.Text;
            int port = int.Parse(PortTextBox.Text);

            try
            {
                _client = new TcpClient();
                await _client.ConnectAsync(ip, port);
                _stream = _client.GetStream();

                _ = Task.Run(() => ReceiveMessages());

                StatusTextBlock.Text = "Serverə qoşuldu. Rəqib gözlənilir...";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Bağlantı xətası: {ex.Message}");
                StatusTextBlock.Text = "Bağlantı xətası. Yenidən cəhd edin.";
                ConnectButton.IsEnabled = true;
            }
        }

        private async Task ReceiveMessages()
        {
            byte[] buffer = new byte[1024];
            try
            {
                while (_client.Connected)
                {
                    int bytesRead = await _stream.ReadAsync(buffer, 0, buffer.Length);
                    if (bytesRead == 0) break;

                    string message = Encoding.UTF8.GetString(buffer, 0, bytesRead).Trim();
                    ProcessMessage(message);
                }
            }
            catch { }
            finally
            {
                Dispatcher.Invoke(() =>
                {
                    StatusTextBlock.Text = "Əlaqə kəsildi.";
                    ConnectButton.IsEnabled = true;
                    GameBoardGrid.IsEnabled = false;
                });
            }
        }

        private void ProcessMessage(string message)
        {
            string[] parts = message.Split('|');
            string command = parts[0];

            Dispatcher.Invoke(() =>
            {
                switch (command)
                {
                    case "STATUS":
                        StatusTextBlock.Text = parts[1];
                        break;

                    case "START":
                        _myMark = parts[1];
                        this.Title = $"Tic-Tac-Toe Client ({_myMark})";
                        StatusTextBlock.Text = parts[2];
                        GameBoardGrid.IsEnabled = (_myMark == "X");
                        break;

                    case "TURN":
                        StatusTextBlock.Text = parts[1];
                        GameBoardGrid.IsEnabled = (parts[1] == "Sizin növbənizdir.");
                        break;

                    case "MOVE_UPDATE":
                        int pos = int.Parse(parts[1]);
                        string mark = parts[2];
                        PlaceMark(pos, mark);
                        break;

                    case "END":
                        GameBoardGrid.IsEnabled = false;
                        if (parts[1] == "WIN")
                        {
                            StatusTextBlock.Text = parts[3];
                        }
                        else if (parts[1] == "TIE")
                        {
                            StatusTextBlock.Text = parts[2];
                        }
                        MessageBox.Show(StatusTextBlock.Text, "Oyun Bitdi");
                        break;
                }
            });
        }

        private void Cell_Click(object sender, RoutedEventArgs e)
        {
            Button clickedButton = sender as Button;

            if (clickedButton != null && string.IsNullOrEmpty(clickedButton.Content?.ToString()))
            {
                int position = int.Parse(clickedButton.Tag.ToString());

                SendMessage($"MOVE|{position}");

                GameBoardGrid.IsEnabled = false;
            }
        }

        private void PlaceMark(int position, string mark)
        {
            foreach (UIElement element in GameBoardGrid.Children)
            {
                if (element is Button button && button.Tag?.ToString() == position.ToString())
                {
                    button.Content = mark;
                    button.Foreground = (mark == "X") ? Brushes.Blue : Brushes.Red;
                    button.IsEnabled = false;
                    break;
                }
            }
        }

        private void SendMessage(string message)
        {
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(message);
                _stream.Write(data, 0, data.Length);
            }
            catch
            {
                MessageBox.Show("Serverlə əlaqə kəsildi. Məlumat göndərilə bilmədi.", "Xəta");
            }
        }
    }
}