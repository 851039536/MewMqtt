# MewMqtt

基于 [MQTTnet](https://github.com/chkr1011/MQTTnet) **3.1.2** 的 MQTT 通信库（.NET Framework 4.8），同时提供**托管客户端**与**嵌入式服务器**两种角色：

- `MqttClientManager`：自动重连、订阅（去重）、字符串/二进制发布、自定义消息回调；
- `MqttServerManager`：用户名/密码鉴权、最大连接数、TLS、WebSocket、持久会话、连接/断开/消息事件。

> 本仓库由 `MewTool` 解决方案中的 `MewTool.Mqtt` 子项目迁出（2026-12），独立版本化管理。行为与迁出前一致，仅重命名程序集与命名空间，见[从 MewTool.Mqtt 迁移](#从-mewtoolmqtt-迁移)。

## 快速开始

```csharp
using MewMqtt;

// 服务器（嵌入式 Broker）
var server = new MqttServerManager("user1", "1234", 1883);
server.ClientConnected  += (s, e) => Console.WriteLine($"连接: {e.ClientId}");
server.MessageReceived  += (s, e) => Console.WriteLine($"消息: {e.ApplicationMessage.Topic}");
await server.StartAsync();

// 客户端
var client = new MqttClientManager();
await client.InitializeAsync("localhost", 1883, "Client1", "user1", "1234");
await client.SubscribeAsync("TOPIC1", qosLevel: 2);
await client.PublishAsync("TOPIC1", "hello", qosLevel: 1);
Console.WriteLine(client.IsConnected);

await client.StopAsync();
await server.StopAsync();
```

## API 概览

### MqttClientManager

| 成员 | 说明 |
|------|------|
| `InitializeAsync(server,port,clientId,username=null,password=null)` | 建立托管客户端并启动（自动重连间隔 5s）；⚠ 不等待首次连接完成 |
| `SubscribeAsync(topic,int qosLevel=1)` | 订阅主题，QoS 0/1/2；同一 topic 重复订阅会被跳过 |
| `PublishAsync(topic,string payload,int qosLevel,bool retain=false)` | 发布字符串，整数 QoS 非法时抛 `ArgumentOutOfRangeException` |
| `PublishAsync(topic,byte[] payload,int qosLevel,bool retain=false)` | 发布二进制 |
| `SetMessageHandler(Action<MqttApplicationMessageReceivedEventArgs>)` | 自定义消息回调（未设置时用内建控制台打印） |
| `StopAsync()` | 停止托管客户端 |
| `IsConnected` | 当前连接状态（未初始化时为 `false`） |

### MqttServerManager（`IDisposable`）

| 成员 | 说明 |
|------|------|
| `MqttServerManager(username,password,port=1883,maxConnections=1000,enableWebSocket=false,persistSessions=false,tlsCertificate=null)` | 构造；用户名/密码在连接校验时**精确匹配** |
| `StartAsync()` / `StopAsync()` | 启动/停止嵌入式服务器 |
| `PublishAsync(topic,payload,qos=AtMostOnce,retain=false)` | 服务端发布；未启动时抛 `InvalidOperationException("MQTT服务器未启动")` |
| `GetConnectedClients()` | 已连接客户端 ID → 连接时间（UTC）字典 |
| `ClientConnected` / `ClientDisconnected` | `ClientConnectedEventArgs{ClientId}` / `ClientDisconnectedEventArgs{ClientId,Reason}` |
| `MessageReceived` | 转发 `MqttApplicationMessageReceivedEventArgs` |
| `Dispose()` | 同步停止并释放 |

## 行为契约（勿擅自更改）

| 场景 | 约定 |
|------|------|
| 客户端 QoS | `ConvertQosLevel` 只接受 0/1/2，其它值抛 `ArgumentOutOfRangeException`（在触达网络前） |
| 订阅去重 | 同一 topic 二次订阅直接返回，不重复下发 SUBSCRIBE |
| 未初始化就调用 | `SubscribeAsync` / `PublishAsync` / `StopAsync` 会因 `_managedClient == null` 抛 `NullReferenceException`；这是迁出前的现状，未加保护 |
| `InitializeAsync` | `StartAsync` 只启动托管客户端，**不保证** 返回时已连上；需要就绪请轮询 `IsConnected` |
| 服务器鉴权 | `c.Username != _username || c.Password != _password` → `BadUserNameOrPassword`，不做哈希/大小写处理 |
| 最大连接数 | `_connectedClients.Count >= _maxConnections` → `QuotaExceeded` |
| TLS | 证书经 `Export(X509ContentType.Pfx)` 使用，监听 `port + 1`，强制 `Tls12` |
| WebSocket | `enableWebSocket` 时额外绑定 `IPAddress.Any` 的默认端点 |

## 从 MewTool.Mqtt 迁移

| 迁移前 | 迁移后 |
|--------|--------|
| 仓库 `MewTool` 的 `src/MewTool.Mqtt/` | 独立仓库 `MewMqtt`（本仓库） |
| 程序集 `MewTool.Mqtt.dll` | `MewMqtt.dll` |
| 命名空间 `MewTool.Mqtt` | `MewMqtt` |
| 类名 `MqttClientManager` / `MqttServerManager` | 不变（原本无 `M_` 前缀） |
| `samples/MewTool.Mqtt.Test`（net9 引用 net48，无法构建） | `samples/MewMqtt.Sample`（net48，可构建可运行） |

迁移只做重命名与样例修复；唯一代码改动是把已过时的 `TopicFilterBuilder` 换成等价的 `MqttTopicFilterBuilder`（MQTTnet 3.1.2 内的重命名），行为不变。

调用方升级：引用改为 `MewMqtt`，`using MewTool.Mqtt;` → `using MewMqtt;`。

## 依赖

| 包 | 版本 | 用途 |
|---|------|------|
| MQTTnet | 3.1.2 | MQTT 协议实现（v3 API：`Client.Options` / `Server`） |
| MQTTnet.Extensions.ManagedClient | 3.1.2 | 托管客户端（自动重连、离线队列） |

## 构建与测试

```bash
dotnet build MewMqtt.sln -c Debug     # 0 warning / 0 error
dotnet test  MewMqtt.sln -c Debug     # 9 passed
dotnet run --project samples/MewMqtt.Sample   # 本机 Broker 演示
```

测试不需要外部 Broker：用例在 `127.0.0.1` 的**临时空闲端口**启动嵌入式服务器，用
`TaskCompletionSource` + 10s 超时等待连接/消息事件，覆盖：

- 未启动发布 → `InvalidOperationException`；
- 初始连接列表为空、启动/停止成对执行；
- 端到端：客户端连接 → 订阅 → 发布 → 服务器收到主题与载荷、`ClientConnected` 触发；
- 错误凭据被拒绝（客户端保持未连接）；
- 客户端 QoS 越界校验与初始 `IsConnected == false`。

## 限制与注意事项

- **仅 net48**：MQTTnet 3.1.2 的 v3 API 与 v4/v5 不兼容，不要照搬新版示例。
- **未覆盖 TLS / WebSocket / 持久会话**：这些分支需要证书与额外端点，测试未覆盖，改动后需人工验证。
- **控制台输出**：两个管理器都会 `Console.WriteLine` 连接/订阅/消息日志，属于既有行为，库内未做成可注入日志。
- **线程**：服务器事件在 MQTTnet 的 IO 线程触发，回调里不要做长耗时操作。
