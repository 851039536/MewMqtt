using System;
using System.Threading.Tasks;

using MewMqtt;

using Xunit;

namespace MewMqtt.Tests
{
    /// <summary>
    /// <see cref="MqttClientManager"/> 的契约测试：不依赖 Broker 的入参校验与初始状态。
    /// </summary>
    public class MqttClientManagerTests
    {
        /// <summary>
        /// 验证发布时 QoS 只接受 0/1/2，其它整数在触达网络前就抛 ArgumentOutOfRangeException。
        /// </summary>
        [Theory]
        [InlineData(-1)]
        [InlineData(3)]
        [InlineData(99)]
        public async Task PublishAsync_WithInvalidQos_ThrowsArgumentOutOfRange(int qos)
        {
            var client = new MqttClientManager();

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => client.PublishAsync("demo/topic","x",qos));
        }

        /// <summary>
        /// 验证未 InitializeAsync 时 IsConnected 为 false（不抛异常）。
        /// </summary>
        [Fact]
        public void IsConnected_InitiallyFalse()
        {
            var client = new MqttClientManager();

            Assert.False(client.IsConnected);
        }
    }
}
