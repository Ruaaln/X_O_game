using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace TicTacToeServer
{
    public class Player
    {
        public TcpClient Client { get; }
        public string Mark { get; }

        public Player(TcpClient client, string mark)
        {
            Client = client;
            Mark = mark;
        }
    }

    public class Program
    {
        private static TcpListener _listener;
        private static List<Player> _players = new List<Player>();
        private static string[] _board = new string[9];
        private static string _currentPlayerMark = "X";
        private const int Port = 8000;
        private static bool _gameStarted = false;
        private static object _lock = new object();

        static async Task Main(string[] args)
        {
            ResetBoard();

            try
            {
                _listener = new TcpListener(IPAddress.Any, Port);
                _listener.Start();
                Console.WriteLine($"Server işə düşdü, Port: {Port}. Clientlər gözlənilir...");

                while (_players.Count < 2)
                {
                    TcpClient client = await _listener.AcceptTcpClientAsync();

                    string mark = _players.Count == 0 ? "X" : "O";

                    var newPlayer = new Player(client, mark);
                    _players.Add(newPlayer);

                    Console.WriteLine($"Oyunçu {mark} qoşuldu. Toplam client: {_players.Count}");

                    if (_players.Count == 1)
                    {
                        SendMessage(newPlayer, "STATUS|Rəqib qoşulana qədər gözləyin.");
                    }
                }

                StartGame();

                var player1Task = Task.Run(() => HandleClient(_players[0]));
                var player2Task = Task.Run(() => HandleClient(_players[1]));

                await Task.WhenAll(player1Task, player2Task);

                Console.WriteLine("Oyun başa çatdı. Server dayandırılır.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Server xətası: {ex.Message}");
            }
            finally
            {
                _listener?.Stop();
            }
        }

        private static void ResetBoard()
        {
            for (int i = 0; i < 9; i++)
            {
                _board[i] = string.Empty;
            }
            _gameStarted = false;
            _currentPlayerMark = "X";
        }

        private static void StartGame()
        {
            _gameStarted = true;
            Console.WriteLine("İki oyunçu qoşuldu. Oyun başladı!");

            SendMessage(_players.First(p => p.Mark == "X"), "START|X|Sizin növbənizdir (X).");
            SendMessage(_players.First(p => p.Mark == "O"), "START|O|Rəqibin növbəsini (X) gözləyin.");
        }

        private static async Task HandleClient(Player player)
        {
            byte[] buffer = new byte[1024];
            NetworkStream stream = player.Client.GetStream();

            try
            {
                while (player.Client.Connected)
                {
                    int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);

                    if (bytesRead == 0) break;

                    string message = Encoding.UTF8.GetString(buffer, 0, bytesRead).Trim();
                    ProcessMessage(player, message);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Oyunçu {player.Mark} ilə əlaqə kəsildi. Xəta: {ex.Message}");
            }
            finally
            {
                Console.WriteLine($"Oyunçu {player.Mark} əlaqəni bitirdi.");

                lock (_lock)
                {
                    if (_gameStarted)
                    {
                        var winner = _players.FirstOrDefault(p => p.Mark != player.Mark);
                        if (winner != null)
                        {
                            SendMessage(winner, $"END|WIN|{winner.Mark}|Rəqibiniz əlaqəni kəsdi. Siz qalib gəldiniz!");
                        }
                        _gameStarted = false;
                    }

                    player.Client.Close();
                    _players.Remove(player);
                }
            }
        }

        private static void ProcessMessage(Player sender, string message)
        {
            string[] parts = message.Split('|');
            string command = parts[0];

            if (command == "MOVE")
            {
                lock (_lock)
                {
                    if (!_gameStarted || sender.Mark != _currentPlayerMark)
                    {
                        SendMessage(sender, "STATUS|Yanlış hərəkət. Sizin növbəniz deyil.");
                        return;
                    }

                    int position = int.Parse(parts[1]);

                    if (position >= 0 && position < 9 && string.IsNullOrEmpty(_board[position]))
                    {
                        _board[position] = sender.Mark;

                        BroadcastMessage($"MOVE_UPDATE|{position}|{sender.Mark}");

                        if (CheckForWin(sender.Mark))
                        {
                            BroadcastMessage($"END|WIN|{sender.Mark}|Qalib: {sender.Mark}!");
                            _gameStarted = false;
                        }
                        else if (_board.All(s => !string.IsNullOrEmpty(s)))
                        {
                            BroadcastMessage("END|TIE|Oyun heç-heçə başa çatdı.");
                            _gameStarted = false;
                        }
                        else
                        {
                            _currentPlayerMark = (sender.Mark == "X") ? "O" : "X";

                            foreach (var player in _players)
                            {
                                if (player.Mark == _currentPlayerMark)
                                {
                                    SendMessage(player, "TURN|Sizin növbənizdir.");
                                }
                                else
                                {
                                    SendMessage(player, $"TURN|Rəqibin ({_currentPlayerMark}) növbəsidir.");
                                }
                            }
                        }
                    }
                    else
                    {
                        SendMessage(sender, "STATUS|Yanlış mövqe seçimi.");
                    }
                }
            }
        }

        private static bool CheckForWin(string mark)
        {
            int[,] winCombos = new int[,]
            {
                {0, 1, 2}, {3, 4, 5}, {6, 7, 8},
                {0, 3, 6}, {1, 4, 7}, {2, 5, 8},
                {0, 4, 8}, {2, 4, 6}
            };

            for (int i = 0; i < 8; i++)
            {
                if (_board[winCombos[i, 0]] == mark &&
                    _board[winCombos[i, 1]] == mark &&
                    _board[winCombos[i, 2]] == mark)
                {
                    return true;
                }
            }
            return false;
        }

        private static void SendMessage(Player player, string message)
        {
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(message);
                player.Client.GetStream().Write(data, 0, data.Length);
            }
            catch { }
        }

        private static void BroadcastMessage(string message)
        {
            foreach (var player in _players.ToList())
            {
                SendMessage(player, message);
            }
        }
    }
}