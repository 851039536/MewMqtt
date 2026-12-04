using MQTTnet;
using MQTTnet.Client.Receiving;
using MQTTnet.Protocol;
using MQTTnet.Server;
using System;
using System.Collections.Generic;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;

namespace MewMqtt
{
    /// <summary>
    /// MQTT服务器管理类
    /// </summary>
    public class MqttServerManager : IDisposable
    {
        // MQTT服务器实例
        private IMqttServer _mqttServer;
        private readonly string _username;
        private readonly string _password;
        private readonly int _port; // 端口号
        private readonly int _maxConnections; // 最大连接数
        private readonly bool _enableWebSocket; // 是否启用WebSocket
        private readonly bool _persistSessions; // 是否持久化会话
        private readonly X509Certificate2 _tlsCertificate; // TLS证书
        private readonly Dictionary<string, DateTime> _connectedClients = new Dictionary<string, DateTime>(); // 已连接的客户端列表

        public event EventHandler<ClientConnectedEventArgs> ClientConnected; // 客户端连接事件
        public event EventHandler<ClientDisconnectedEventArgs> ClientDisconnected; // 客户端断开连接事件
        public event EventHandler<MqttApplicationMessageReceivedEventArgs> MessageReceived; // 消息接收事件

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="username"></param>
        /// <param name="password"></param>
        /// <param name="port"></param>
        /// <param name="maxConnections"></param>
        /// <param name="enableWebSocket"></param>
        /// <param name="persistSessions"></param>
        /// <param name="tlsCertificate"></param>
        public MqttServerManager(string username, string password, int port = 1883, 
            int maxConnections = 1000, bool enableWebSocket = false, 
            bool persistSessions = false, X509Certificate2 tlsCertificate = null)
        {
            _username = username;
            _password = password;
            _port = port;
            _maxConnections = maxConnections;
            _enableWebSocket = enableWebSocket;
            _persistSessions = persistSessions;
            _tlsCertificate = tlsCertificate;
        }

        public async Task StartAsync()
        {
            var optionsBuilder = CreateServerOptions();
            _mqttServer = new MqttFactory().CreateMqttServer();
        
            SetupEventHandlers();
        
            await _mqttServer.StartAsync(optionsBuilder.Build());
            Console.WriteLine($"MQTT Server已启动，监听端口: {_port}");
            if (_enableWebSocket)
            {
                Console.WriteLine($"WebSocket支持已启用");
            }
            if (_tlsCertificate != null)
            {
                Console.WriteLine($"TLS加密已启用");
            }
        }

        public async Task StopAsync()
        {
            if (_mqttServer != null)
            {
                await _mqttServer.StopAsync();
                _connectedClients.Clear();
                Console.WriteLine("MQTT Server已停止");
            }
        }

        /// <summary>
        /// 发布消息
        /// </summary>
        /// <param name="topic"></param>
        /// <param name="payload"></param>
        /// <param name="qos"></param>
        /// <param name="retain"></param>
        /// <exception cref="InvalidOperationException"></exception>
        public async Task PublishAsync(string topic, string payload, 
            MqttQualityOfServiceLevel qos = MqttQualityOfServiceLevel.AtMostOnce, 
            bool retain = false)
        {
            if (_mqttServer == null)
                throw new InvalidOperationException("MQTT服务器未启动");

            var message = new MqttApplicationMessageBuilder()
                .WithTopic(topic)
                .WithPayload(payload)
                .WithQualityOfServiceLevel(qos)
                .WithRetainFlag(retain)
                .Build();

            await _mqttServer.PublishAsync(message);
        }

        public IReadOnlyDictionary<string, DateTime> GetConnectedClients()
        {
            return _connectedClients;
        }

        private MqttServerOptionsBuilder CreateServerOptions()
        {
            var optionsBuilder = new MqttServerOptionsBuilder()
                                 .WithDefaultEndpointPort(_port)
                                 .WithConnectionValidator(ValidateConnection)
                                 .WithSubscriptionInterceptor(InterceptSubscription)
                                 .WithApplicationMessageInterceptor(InterceptMessage)
                                 .WithMaxPendingMessagesPerClient(100);
            // 持久会话设置
            if (_persistSessions)
            {
                optionsBuilder.WithPersistentSessions();
            }
            if (_enableWebSocket)
            {
                optionsBuilder.WithDefaultEndpointBoundIPAddress(System.Net.IPAddress.Any)
                              .WithDefaultEndpoint();
            }
            if (_tlsCertificate != null)
            {
                optionsBuilder.WithEncryptedEndpoint()
                              .WithEncryptedEndpointPort(_port + 1)
                              .WithEncryptionCertificate(_tlsCertificate.Export(X509ContentType.Pfx))
                              .WithEncryptionSslProtocol(System.Security.Authentication.SslProtocols.Tls12);
            }
            return optionsBuilder;
        }

        private void ValidateConnection(MqttConnectionValidatorContext c)
        {
            if (_connectedClients.Count >= _maxConnections)
            {
                c.ReasonCode = MqttConnectReasonCode.QuotaExceeded;
                return;
            }

            if (c.Username != _username)
            {
                c.ReasonCode = MqttConnectReasonCode.BadUserNameOrPassword;
                return;
            }
            
            if (c.Password != _password)
            {
                c.ReasonCode = MqttConnectReasonCode.BadUserNameOrPassword;
                return;
            }
            
            c.ReasonCode = MqttConnectReasonCode.Success;
        }

        private void InterceptSubscription(MqttSubscriptionInterceptorContext c)
        {
            Console.WriteLine($"客户端[{c.ClientId}]订阅主题: {c.TopicFilter.Topic}");
            c.AcceptSubscription = true;
        }

        private void InterceptMessage(MqttApplicationMessageInterceptorContext c)
        {
            Console.WriteLine($"消息拦截: 客户端[{c.ClientId}]发布到主题[{c.ApplicationMessage.Topic}]");
            c.AcceptPublish = true;
        }

        private void SetupEventHandlers()
        {
            _mqttServer.ClientConnectedHandler = new MqttServerClientConnectedHandlerDelegate(e =>
            {
                _connectedClients[e.ClientId] = DateTime.UtcNow;
                Console.WriteLine($"客户端[{e.ClientId}]已连接，协议版本：{e.ProtocolVersion}");
                ClientConnected?.Invoke(this, new ClientConnectedEventArgs(e.ClientId));
            });

            _mqttServer.ClientDisconnectedHandler = new MqttServerClientDisconnectedHandlerDelegate(e =>
            {
                _connectedClients.Remove(e.ClientId);
                Console.WriteLine($"客户端断开连接: {e.ClientId}, 原因: {e.DisconnectType}");
                ClientDisconnected?.Invoke(this, new ClientDisconnectedEventArgs(e.ClientId, e.DisconnectType.ToString()));
            });

            _mqttServer.ApplicationMessageReceivedHandler = new MqttApplicationMessageReceivedHandlerDelegate(e =>
            {
                string payloadString = Encoding.UTF8.GetString(e.ApplicationMessage.Payload);
                Console.WriteLine($"收到来自客户端[{e.ClientId}]的消息: 主题[{e.ApplicationMessage.Topic}], QoS[{e.ApplicationMessage.QualityOfServiceLevel}], 保留[{e.ApplicationMessage.Retain}], 内容: {payloadString}");
                MessageReceived?.Invoke(this, e);
            });

            _mqttServer.ClientSubscribedTopicHandler = new MqttServerClientSubscribedTopicHandlerDelegate(e =>
            {
                Console.WriteLine($"客户端[{e.ClientId}]订阅主题成功: {e.TopicFilter.Topic}");
            });

            _mqttServer.ClientUnsubscribedTopicHandler = new MqttServerClientUnsubscribedTopicHandlerDelegate(e =>
            {
                Console.WriteLine($"客户端[{e.ClientId}]取消订阅主题: {e.TopicFilter}");
            });
        }

        public void Dispose()
        {
            StopAsync().GetAwaiter().GetResult();
            _mqttServer?.Dispose();
        }
    }

    public class ClientConnectedEventArgs : EventArgs
    {
        public string ClientId { get; }

        public ClientConnectedEventArgs(string clientId)
        {
            ClientId = clientId;
        }
    }

    public class ClientDisconnectedEventArgs : EventArgs
    {
        public string ClientId { get; }
        public string Reason { get; }

        public ClientDisconnectedEventArgs(string clientId, string reason)
        {
            ClientId = clientId;
            Reason = reason;
        }
    }
}
