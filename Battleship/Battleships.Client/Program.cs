using Battleships.Client;

var host = args.Length >= 1 ? args[0] : "127.0.0.1";
var port = args.Length >= 2 && int.TryParse(args[1], out var p) ? p : 5000;

Console.WriteLine($"£¹czenie z serwerem {host}:{port} ...");
await new GameClient(host, port).StartAsync();

