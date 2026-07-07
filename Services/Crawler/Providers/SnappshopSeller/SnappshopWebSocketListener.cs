using System.Net.WebSockets;
using System.Text;
using Crawler.Models.Shops.SnappshopSeller;
using Newtonsoft.Json;
using Serilog;

namespace Crawler.Providers.SnappshopSeller;

/// <summary>
/// WebSocket listener for Snappshop Seller Panel real-time updates
/// Uses MQTT over WebSocket protocol (wss://push.snappshop.ir/ws)
/// </summary>
public class SnappshopWebSocketListener : IAsyncDisposable
{
    private ClientWebSocket? _webSocket;
    private CancellationTokenSource? _cts;
    private Task? _receiveTask;
    private bool _isConnected;
    private readonly List<string> _vendorCodes;
    private string? _bearerToken;

    private const string WebSocketUrl = "wss://push.snappshop.ir/ws";

    public event EventHandler<OrderUpdateMessage>? OnOrderUpdate;
    public event EventHandler<InventoryUpdateMessage>? OnInventoryUpdate;
    public event EventHandler<SnappshopPushMessage>? OnMessage;
    public event EventHandler<string>? OnError;
    public event EventHandler? OnConnected;
    public event EventHandler? OnDisconnected;

    public bool IsConnected => _isConnected;

    public SnappshopWebSocketListener()
    {
        _vendorCodes = new List<string>();
    }

    /// <summary>
    /// Configure authentication
    /// </summary>
    public void SetAuthToken(string bearerToken, IEnumerable<string> vendorCodes)
    {
        _bearerToken = bearerToken;
        _vendorCodes.Clear();
        _vendorCodes.AddRange(vendorCodes);
    }

    /// <summary>
    /// Connect to WebSocket and start listening
    /// </summary>
    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (_isConnected)
        {
            Log.Warning("WebSocket already connected");
            return;
        }

        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        try
        {
            _webSocket = new ClientWebSocket();

            // Set WebSocket options
            _webSocket.Options.SetRequestHeader("Origin", "https://seller.snappshop.ir");
            _webSocket.Options.SetRequestHeader("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36");
            _webSocket.Options.AddSubProtocol("mqtt");

            Log.Information("Connecting to Snappshop WebSocket: {Url}", WebSocketUrl);

            await _webSocket.ConnectAsync(new Uri(WebSocketUrl), _cts.Token);

            _isConnected = true;
            OnConnected?.Invoke(this, EventArgs.Empty);
            Log.Information("WebSocket connected successfully");

            // Send MQTT CONNECT packet
            await SendMqttConnectAsync();

            // Subscribe to vendor topics
            foreach (var vendorCode in _vendorCodes)
            {
                await SubscribeToVendorAsync(vendorCode);
            }

            // Start receive loop
            _receiveTask = ReceiveLoopAsync(_cts.Token);
        }
        catch (Exception ex)
        {
            _isConnected = false;
            Log.Error(ex, "Failed to connect to WebSocket");
            OnError?.Invoke(this, ex.Message);
            throw;
        }
    }

    private async Task SendMqttConnectAsync()
    {
        if (_webSocket == null || string.IsNullOrEmpty(_bearerToken)) return;

        // Build MQTT CONNECT packet
        var clientId = $"mqttClient-{_vendorCodes.FirstOrDefault()}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
        var username = _vendorCodes.FirstOrDefault() ?? "";

        var packet = BuildMqttConnectPacket(clientId, username, _bearerToken);
        await SendPacketAsync(packet);

        Log.Debug("Sent MQTT CONNECT packet");
    }

    private async Task SubscribeToVendorAsync(string vendorCode)
    {
        if (_webSocket == null) return;

        // Subscribe to vendor topic
        var topic = $"v-{vendorCode}";
        var packet = BuildMqttSubscribePacket(topic);
        await SendPacketAsync(packet);

        Log.Debug("Subscribed to topic: {Topic}", topic);
    }

    private async Task SendPacketAsync(byte[] packet)
    {
        if (_webSocket == null || _webSocket.State != WebSocketState.Open)
            return;

        await _webSocket.SendAsync(
            new ArraySegment<byte>(packet),
            WebSocketMessageType.Binary,
            true,
            _cts?.Token ?? default);
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        var buffer = new byte[8192];

        try
        {
            while (!ct.IsCancellationRequested && _webSocket?.State == WebSocketState.Open)
            {
                var result = await _webSocket.ReceiveAsync(
                    new ArraySegment<byte>(buffer),
                    ct);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    Log.Information("WebSocket closed by server");
                    break;
                }

                if (result.Count > 0)
                {
                    await ProcessMessageAsync(buffer, result.Count);
                }
            }
        }
        catch (OperationCanceledException)
        {
            Log.Information("WebSocket receive loop cancelled");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error in WebSocket receive loop");
            OnError?.Invoke(this, ex.Message);
        }
        finally
        {
            _isConnected = false;
            OnDisconnected?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task ProcessMessageAsync(byte[] data, int length)
    {
        try
        {
            // Parse MQTT packet
            var packetType = (data[0] >> 4) & 0x0F;

            switch (packetType)
            {
                case 2: // CONNACK
                    Log.Information("MQTT CONNACK received - connection established");
                    break;

                case 3: // PUBLISH
                    await ProcessPublishPacketAsync(data, length);
                    break;

                case 9: // SUBACK
                    Log.Debug("MQTT SUBACK received");
                    break;

                case 13: // PINGRESP
                    Log.Debug("MQTT PINGRESP received");
                    break;

                default:
                    Log.Debug("Unknown MQTT packet type: {Type}", packetType);
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error processing WebSocket message");
        }
    }

    private async Task ProcessPublishPacketAsync(byte[] data, int length)
    {
        try
        {
            // Skip fixed header and variable header to get to payload
            int offset = 2; // Skip packet type and remaining length (simplified)

            // Read remaining length (variable-length encoding)
            int remainingLength = 0;
            int multiplier = 1;
            int idx = 1;
            byte encodedByte;
            do
            {
                encodedByte = data[idx++];
                remainingLength += (encodedByte & 127) * multiplier;
                multiplier *= 128;
            } while ((encodedByte & 128) != 0);

            offset = idx;

            // Read topic length
            int topicLength = (data[offset] << 8) | data[offset + 1];
            offset += 2;

            // Read topic
            string topic = Encoding.UTF8.GetString(data, offset, topicLength);
            offset += topicLength;

            // Read payload
            int payloadLength = length - offset;
            if (payloadLength > 0)
            {
                string payload = Encoding.UTF8.GetString(data, offset, payloadLength);

                Log.Debug("MQTT PUBLISH: Topic={Topic}, Payload={Payload}", topic, payload);

                // Parse and dispatch message
                await DispatchMessageAsync(topic, payload);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error parsing PUBLISH packet");
        }
    }

    private async Task DispatchMessageAsync(string topic, string payload)
    {
        try
        {
            var message = JsonConvert.DeserializeObject<SnappshopPushMessage>(payload);
            if (message == null) return;

            message.Timestamp = DateTime.UtcNow.ToString("o");
            OnMessage?.Invoke(this, message);

            // Dispatch based on event type
            switch (message.Type?.ToLower())
            {
                case "order":
                case "new_order":
                case "order_update":
                    var orderUpdate = JsonConvert.DeserializeObject<OrderUpdateMessage>(
                        message.Data?.ToString() ?? "{}");
                    if (orderUpdate != null)
                    {
                        OnOrderUpdate?.Invoke(this, orderUpdate);
                    }
                    break;

                case "inventory":
                case "stock_update":
                case "price_update":
                    var inventoryUpdate = JsonConvert.DeserializeObject<InventoryUpdateMessage>(
                        message.Data?.ToString() ?? "{}");
                    if (inventoryUpdate != null)
                    {
                        OnInventoryUpdate?.Invoke(this, inventoryUpdate);
                    }
                    break;

                default:
                    Log.Debug("Unknown message type: {Type}", message.Type);
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error dispatching message");
        }
    }

    /// <summary>
    /// Send MQTT PINGREQ to keep connection alive
    /// </summary>
    public async Task SendPingAsync()
    {
        if (_webSocket?.State == WebSocketState.Open)
        {
            var pingPacket = new byte[] { 0xC0, 0x00 }; // PINGREQ
            await SendPacketAsync(pingPacket);
            Log.Debug("Sent MQTT PINGREQ");
        }
    }

    /// <summary>
    /// Disconnect from WebSocket
    /// </summary>
    public async Task DisconnectAsync()
    {
        if (!_isConnected) return;

        _cts?.Cancel();

        if (_webSocket?.State == WebSocketState.Open)
        {
            try
            {
                // Send MQTT DISCONNECT
                var disconnectPacket = new byte[] { 0xE0, 0x00 };
                await SendPacketAsync(disconnectPacket);

                await _webSocket.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "Closing",
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Error during WebSocket disconnect");
            }
        }

        _isConnected = false;
        Log.Information("WebSocket disconnected");
    }

    #region MQTT Packet Builders

    private static byte[] BuildMqttConnectPacket(string clientId, string username, string password)
    {
        using var ms = new MemoryStream();
        using var writer = new BinaryWriter(ms);

        // Variable header
        var protocolName = Encoding.UTF8.GetBytes("MQTT");
        var clientIdBytes = Encoding.UTF8.GetBytes(clientId);
        var usernameBytes = Encoding.UTF8.GetBytes(username);
        var passwordBytes = Encoding.UTF8.GetBytes(password);

        // Calculate remaining length
        int remainingLength = 2 + protocolName.Length + // Protocol name
                             1 + // Protocol version
                             1 + // Connect flags
                             2 + // Keep alive
                             2 + clientIdBytes.Length + // Client ID
                             2 + usernameBytes.Length + // Username
                             2 + passwordBytes.Length; // Password

        // Fixed header
        writer.Write((byte)0x10); // CONNECT packet type
        WriteVariableLength(writer, remainingLength);

        // Variable header
        WriteUtf8String(writer, "MQTT");
        writer.Write((byte)0x04); // Protocol version 3.1.1
        writer.Write((byte)0xC2); // Connect flags: username, password, clean session
        writer.Write((byte)0xEA); // Keep alive MSB
        writer.Write((byte)0x60); // Keep alive LSB (60000ms)

        // Payload
        WriteUtf8String(writer, clientId);
        WriteUtf8String(writer, username);
        WriteUtf8String(writer, password);

        return ms.ToArray();
    }

    private static byte[] BuildMqttSubscribePacket(string topic)
    {
        using var ms = new MemoryStream();
        using var writer = new BinaryWriter(ms);

        var topicBytes = Encoding.UTF8.GetBytes(topic);
        int remainingLength = 2 + // Packet identifier
                             2 + topicBytes.Length + // Topic
                             1; // QoS

        // Fixed header
        writer.Write((byte)0x82); // SUBSCRIBE packet type
        WriteVariableLength(writer, remainingLength);

        // Variable header
        writer.Write((byte)0x00); // Packet ID MSB
        writer.Write((byte)0x01); // Packet ID LSB

        // Payload
        WriteUtf8String(writer, topic);
        writer.Write((byte)0x00); // QoS 0

        return ms.ToArray();
    }

    private static void WriteVariableLength(BinaryWriter writer, int length)
    {
        do
        {
            byte encodedByte = (byte)(length % 128);
            length /= 128;
            if (length > 0)
            {
                encodedByte |= 128;
            }
            writer.Write(encodedByte);
        } while (length > 0);
    }

    private static void WriteUtf8String(BinaryWriter writer, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        writer.Write((byte)(bytes.Length >> 8));
        writer.Write((byte)(bytes.Length & 0xFF));
        writer.Write(bytes);
    }

    #endregion

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();

        _cts?.Dispose();
        _webSocket?.Dispose();

        if (_receiveTask != null)
        {
            try
            {
                await _receiveTask;
            }
            catch { }
        }
    }
}

/// <summary>
/// Background service for continuous WebSocket monitoring
/// </summary>
public class SnappshopWebSocketMonitor : IAsyncDisposable
{
    private readonly SnappshopWebSocketListener _listener;
    private CancellationTokenSource? _cts;
    private Task? _monitorTask;
    private readonly TimeSpan _reconnectDelay = TimeSpan.FromSeconds(30);
    private readonly TimeSpan _pingInterval = TimeSpan.FromSeconds(30);

    public SnappshopWebSocketMonitor()
    {
        _listener = new SnappshopWebSocketListener();
    }

    public SnappshopWebSocketListener Listener => _listener;

    /// <summary>
    /// Start monitoring with auto-reconnect
    /// </summary>
    public async Task StartAsync(string bearerToken, IEnumerable<string> vendorCodes, CancellationToken ct = default)
    {
        _listener.SetAuthToken(bearerToken, vendorCodes);
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        _monitorTask = RunMonitorLoopAsync(_cts.Token);
    }

    private async Task RunMonitorLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _listener.ConnectAsync(ct);

                // Keep connection alive with periodic pings
                while (_listener.IsConnected && !ct.IsCancellationRequested)
                {
                    await Task.Delay(_pingInterval, ct);
                    await _listener.SendPingAsync();
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "WebSocket connection error, reconnecting in {Delay}s...",
                    _reconnectDelay.TotalSeconds);
            }

            if (!ct.IsCancellationRequested)
            {
                await Task.Delay(_reconnectDelay, ct);
            }
        }
    }

    /// <summary>
    /// Stop monitoring
    /// </summary>
    public async Task StopAsync()
    {
        _cts?.Cancel();
        await _listener.DisconnectAsync();

        if (_monitorTask != null)
        {
            try
            {
                await _monitorTask;
            }
            catch { }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        await _listener.DisposeAsync();
        _cts?.Dispose();
    }
}
