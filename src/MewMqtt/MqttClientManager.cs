using MQTTnet;
using MQTTnet.Client.Options;
using MQTTnet.Extensions.ManagedClient;
using MQTTnet.Protocol;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace MewMqtt
{
    /// <summary>
    /// MQTT客户端管理类
    /// </summary>
    public class MqttClientManager
    {
        private IManagedMqttClient _managedClient;
        private readonly List<string> _subscribedTopics = new List<string>();
        private Action<MqttApplicationMessageReceivedEventArgs> _messageHandler;

        public async Task InitializeAsync(string server,int port,string clientId,string username = null,string password = null)
        {
            var options = new ManagedMqttClientOptionsBuilder()
                          .WithAutoReconnectDelay(TimeSpan.FromSeconds(5))
                          .WithClientOptions(new MqttClientOptionsBuilder()
                                             .WithTcpServer(server,port)
                                             .WithClientId(clientId)
                                             .WithCredentials(username,password)
                                             .Build())
                          .Build();

            _managedClient = new MqttFactory().CreateManagedMqttClient();

            _managedClient.UseConnectedHandler(e =>
            {
                Console.WriteLine("Connected to MQTT broker.");
            });

            _managedClient.UseDisconnectedHandler(e =>
            {
                Console.WriteLine("Disconnected from MQTT broker.");
            });
            // 设置默认消息处理器
            _managedClient.UseApplicationMessageReceivedHandler(e =>
            {
                if(_messageHandler != null)
                {
                    _messageHandler(e);
                } else
                {
                    DefaultMessageHandler(e);
                }
            });

            await _managedClient.StartAsync(options);
        }

        private void DefaultMessageHandler(MqttApplicationMessageReceivedEventArgs e)
        {
            Console.WriteLine("Received message:");
            Console.WriteLine($"Topic: {e.ApplicationMessage.Topic}");
            Console.WriteLine($"Payload: {Encoding.UTF8.GetString(e.ApplicationMessage.Payload)}");
            Console.WriteLine($"QoS: {e.ApplicationMessage.QualityOfServiceLevel}");
            Console.WriteLine($"Retain: {e.ApplicationMessage.Retain}");
        }

        #region 订阅主题

        /// <summary>
        /// 订阅主题
        /// </summary>
        /// <param name="topic"></param>
        /// <param name="qosLevel"></param>
        public async Task SubscribeAsync(string topic,int qosLevel = 1)
        {
            var qosLevel2 = MqttQualityOfServiceLevel.AtLeastOnce;
            switch(qosLevel)
            {
            case 1:
                qosLevel2 = MqttQualityOfServiceLevel.AtLeastOnce;
                break;
            case 2:
                qosLevel2 = MqttQualityOfServiceLevel.ExactlyOnce;
                break;
            case 0:
                qosLevel2 = MqttQualityOfServiceLevel.AtMostOnce;
                break;
            }

            if(!_subscribedTopics.Contains(topic))
            {
                await _managedClient.SubscribeAsync(new MqttTopicFilterBuilder().WithTopic(topic).WithQualityOfServiceLevel(qosLevel2).Build());
                _subscribedTopics.Add(topic);
            }
        }

        #endregion

        /// <summary>
        /// 自定义处理逻辑
        /// </summary>
        /// <param name="handler"></param>
        public void SetMessageHandler(Action<MqttApplicationMessageReceivedEventArgs> handler)
        {
            _messageHandler = handler;
        }

        /// <summary>
        /// 发布消息（使用枚举指定QoS级别）
        /// </summary>
        private async Task PublishAsync(string topic,string payload,
                                        MqttQualityOfServiceLevel qosLevel = MqttQualityOfServiceLevel.AtLeastOnce,
                                        bool retain = false)
        {
            await PublishAsync(topic,Encoding.UTF8.GetBytes(payload),qosLevel,retain);
        }

        /// <summary>
        /// 发布消息（使用整数指定QoS级别）
        /// </summary>
        public async Task PublishAsync(string topic,string payload,
                                       int qosLevel,bool retain = false)
        {
            await PublishAsync(topic,payload,ConvertQosLevel(qosLevel),retain);
        }

        /// <summary>
        /// 发布二进制消息（使用枚举指定QoS级别）
        /// </summary>
        private async Task PublishAsync(string topic,byte[] payload,
                                        MqttQualityOfServiceLevel qosLevel = MqttQualityOfServiceLevel.AtLeastOnce,
                                        bool retain = false)
        {
            var message = new MqttApplicationMessageBuilder()
                          .WithTopic(topic)
                          .WithPayload(payload)
                          .WithQualityOfServiceLevel(qosLevel)
                          .WithRetainFlag(retain)
                          .Build();
            await _managedClient.PublishAsync(message);
        }

        /// <summary>
        /// 发布二进制消息（使用整数指定QoS级别）
        /// </summary>
        public async Task PublishAsync(string topic,byte[] payload,
                                       int qosLevel,bool retain = false)
        {
            await PublishAsync(topic,payload,ConvertQosLevel(qosLevel),retain);
        }

        // QoS级别转换方法
        private MqttQualityOfServiceLevel ConvertQosLevel(int qosLevel)
        {
            return qosLevel switch
            {
                0 => MqttQualityOfServiceLevel.AtMostOnce,
                1 => MqttQualityOfServiceLevel.AtLeastOnce,
                2 => MqttQualityOfServiceLevel.ExactlyOnce,
                _ => throw new ArgumentOutOfRangeException(nameof(qosLevel),"QoS level must be 0, 1 or 2")
            };
        }

        public async Task StopAsync()
        {
            await _managedClient.StopAsync();
        }

        public bool IsConnected => _managedClient?.IsConnected ?? false;
    }
}