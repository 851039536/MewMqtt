using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

using MewMqtt;

using Xunit;

namespace MewMqtt.Tests
{
    /// <summary>
    /// <see cref="MqttServerManager"/> 的契约与本地回环集成测试。
    /// 不需要外部 Broker：用例在 127.0.0.1 的临时端口起嵌入式服务器，结束后停止并释放。
    /// 等待事件用 <see cref="TaskCompletionSource{TResult}"/> + 超时，避免固定 Sleep 造成的偶发失败。
    /// </summary>
    public class MqttServerManagerTests
    {
        private const string UserName = "user1";
        private const string Password = "1234";
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        /// <summary>
        /// 取一个当前空闲的本地端口，降低与其它进程抢 1883 的概率。
        /// </summary>
        private static int GetFreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback,0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        /// <summary>
        /// 验证服务器未启动时 PublishAsync 抛出 InvalidOperationException（源码文档化的前置条件）。
        /// </summary>
        [Fact]
        public async Task PublishAsync_BeforeStart_ThrowsInvalidOperationException()
        {
            using var server = new MqttServerManager(UserName,Password,GetFreePort());

            await Assert.ThrowsAsync<InvalidOperationException>(() => server.PublishAsync("demo/topic","x"));
        }

        /// <summary>
        /// 验证服务器刚构造、尚未启动时连接列表为空。
        /// </summary>
        [Fact]
        public void GetConnectedClients_InitiallyEmpty()
        {
            using var server = new MqttServerManager(UserName,Password,GetFreePort());

            Assert.Empty(server.GetConnectedClients());
        }

        /// <summary>
        /// 验证 StartAsync/StopAsync 可以成对执行，不抛异常。
        /// </summary>
        [Fact]
        public async Task StartAsync_ThenStopAsync_DoesNotThrow()
        {
            using var server = new MqttServerManager(UserName,Password,GetFreePort());

            await server.StartAsync();
            await server.StopAsync();

            Assert.Empty(server.GetConnectedClients());
        }

        /// <summary>
        /// 端到端：本地服务器 + 托管客户端，验证 ClientConnected 事件、客户端订阅发布、
        /// 服务器 MessageReceived 收到的主题与载荷。
        /// </summary>
        [Fact]
        public async Task ClientPublishes_ServerReceivesMessageAndConnectionEvent()
        {
            int port = GetFreePort();
            using var server = new MqttServerManager(UserName,Password,port);
            var connected = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

            server.ClientConnected += (s,e) => connected.TrySetResult(e.ClientId);
            server.MessageReceived += (s,e) => received.TrySetResult(
                $"{e.ApplicationMessage.Topic}|{Encoding.UTF8.GetString(e.ApplicationMessage.Payload)}");

            await server.StartAsync();
            var client = new MqttClientManager();
            try
            {
                await client.InitializeAsync("127.0.0.1",port,"client-1",UserName,Password);
                await client.SubscribeAsync("demo/topic",1);
                await client.PublishAsync("demo/topic","hello",1);

                Task connectedTask = await Task.WhenAny(connected.Task,Task.Delay(Timeout));
                Assert.Same(connected.Task,connectedTask);
                Assert.Equal("client-1",await connected.Task);

                Task receivedTask = await Task.WhenAny(received.Task,Task.Delay(Timeout));
                Assert.Same(received.Task,receivedTask);
                Assert.Equal("demo/topic|hello",await received.Task);
            }
            finally
            {
                await client.StopAsync();
                await server.StopAsync();
            }
        }

        /// <summary>
        /// 验证连接凭据错误时服务器拒绝连接：客户端不会进入已连接状态。
        /// </summary>
        [Fact]
        public async Task WrongCredentials_ClientStaysDisconnected()
        {
            int port = GetFreePort();
            using var server = new MqttServerManager(UserName,Password,port);
            await server.StartAsync();

            var client = new MqttClientManager();
            try
            {
                await client.InitializeAsync("127.0.0.1",port,"client-bad","wrong","wrong");

                // 托管客户端会自动重连，给一个宽限期后仍应保持未连接
                await Task.Delay(2000);
                Assert.False(client.IsConnected);
                Assert.Empty(server.GetConnectedClients());
            }
            finally
            {
                await client.StopAsync();
                await server.StopAsync();
            }
        }
    }
}
