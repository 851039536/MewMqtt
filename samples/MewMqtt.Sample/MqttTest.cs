using System;
using System.Threading.Tasks;

using MewMqtt;

namespace MewMqtt.Sample
{
    /// <summary>
    /// MQTT 客户端 / 嵌入式服务器的最小演示。
    /// 默认连本机 1883 端口；把 Host/Port 改成你的 Broker 地址即可。
    /// </summary>
    public class MqttTest
    {
        private const string Host = "localhost";
        private const int Port = 1883;
        private const string UserName = "user1";
        private const string Password = "1234";

        /// <summary>
        /// 客户端示例：连接、订阅、循环发布，输入 exit 退出。
        /// </summary>
        public static async Task ClientRun()
        {
            var mqttClientManager = new MqttClientManager();
            await mqttClientManager.InitializeAsync(Host,Port,"Client1",UserName,Password);
            await mqttClientManager.SubscribeAsync("TOPIC1",2);

            // 自定义消息处理（不设置则用内建的控制台打印）
            mqttClientManager.SetMessageHandler(e =>
            {
                Console.WriteLine($"Topic: {e.ApplicationMessage.Topic}");
                Console.WriteLine($"Payload: {System.Text.Encoding.UTF8.GetString(e.ApplicationMessage.Payload)}");
                Console.WriteLine($"QoS: {e.ApplicationMessage.QualityOfServiceLevel}");
                Console.WriteLine($"Retain: {e.ApplicationMessage.Retain}");
            });

            while(true)
            {
                Console.WriteLine("Enter a message to send (or type 'exit' to quit):");
                string input = Console.ReadLine();

                if(input.ToLower() == "exit")
                {
                    break;
                }

                // 字符串 + 整数 QoS
                await mqttClientManager.PublishAsync("TOPIC1",input,1);
                // 二进制 + 整数 QoS
                // await mqttClientManager.PublishAsync("TOPIC1", new byte[] { 0x01, 0x02 }, 2);
            }

            await mqttClientManager.StopAsync();
        }

        /// <summary>
        /// 服务器示例：启动本地 Broker（user1/1234），回车退出。
        /// </summary>
        public static async Task ServerRun()
        {
            var mqttServer = new MqttServerManager(UserName,Password,Port);
            mqttServer.ClientConnected += (s,e) => Console.WriteLine($"新客户端连接: {e.ClientId}");
            mqttServer.MessageReceived += (s,e) =>
                Console.WriteLine($"收到消息: [{e.ApplicationMessage.Topic}] {System.Text.Encoding.UTF8.GetString(e.ApplicationMessage.Payload)}");

            try
            {
                await mqttServer.StartAsync();
                Console.WriteLine("按回车退出...");
                Console.ReadLine();
            }
            finally
            {
                await mqttServer.StopAsync();
            }
        }
    }
}
