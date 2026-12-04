# AGENTS.md — MewMqtt 开发代理规则

独立 .NET Framework 4.8 MQTT 库，由 `MewTool` 解决方案的 `MewTool.Mqtt` 迁出（2026-12），
对外命名空间 `MewMqtt`，类 `MqttClientManager` / `MqttServerManager`。**不依赖 MewTool 任何项目**。

> 命名来源：遵循 MewTool 的「迁出模块的命名约定」——仓库/程序集/命名空间取 `Mew` + 功能名
> （`MewTool.Mqtt` → `MewMqtt`）；类名原本没有 `M_` 前缀，保持不变。

## 项目结构

| 项目 | 职责 |
|------|------|
| `src/MewMqtt` | 类库：托管客户端 + 嵌入式服务器 |
| `tests/MewMqtt.Tests` | xUnit 测试（net48，本地回环 Broker 集成 + 纯契约用例） |
| `samples/MewMqtt.Sample` | net48 控制台演示（C# 9 顶层语句，仅此工程覆盖 LangVersion） |

- 库与测试 **net48、`LangVersion` 8.0**（`Directory.Build.props`）；样例工程单独 `LangVersion 9.0` 用于顶层语句。
- 唯一第三方依赖 **MQTTnet 3.1.2 + MQTTnet.Extensions.ManagedClient 3.1.2**（CPM 登记）。
  **不要升级到 MQTTnet 4/5**：`Client.Options`、`MqttServer`、`IManagedMqttClient` 等 API 全部改名，属于破坏性重写。
- `nuget.config` 先查本地 `..\MewTool\packages` 再走 nuget.org（离线可用），**不要删除或清空本地源**。

## 构建与测试

```bash
dotnet build MewMqtt.sln -c Debug     # 0 warning / 0 error
dotnet test  MewMqtt.sln -c Debug     # 当前 9 passed（含本地 Broker 端到端）
```

- 测试自带 Broker：用 `TcpListener(IPAddress.Loopback, 0)` 取空闲端口，**不要写死 1883**。
- 等待异步事件一律 `TaskCompletionSource` + 超时（`Task.WhenAny`），不要 `Thread.Sleep` 后直接断言。
- 本机默认 SDK 是预览版（11.0 rc），出现 `NETSDK1057` 属正常提示。

## 行为契约（不要“顺手修正”）

| 位置 | 约定 |
|------|------|
| `MqttClientManager.ConvertQosLevel` | 只接受 0/1/2，其它整数抛 `ArgumentOutOfRangeException`，且在访问 `_managedClient` 之前 |
| `MqttClientManager.SubscribeAsync` | `_subscribedTopics` 去重，同一 topic 二次订阅直接返回 |
| 未初始化调用 | `SubscribeAsync`/`PublishAsync`/`StopAsync` 抛 `NullReferenceException`；**不要**改成静默或自定义异常，除用户明确要求 |
| `InitializeAsync` | `StartAsync` 返回不代表已连接；`IsConnected` 由托管客户端状态决定 |
| `MqttServerManager.PublishAsync` | 未启动抛 `InvalidOperationException("MQTT服务器未启动")` |
| 鉴权 | 用户名/密码精确字符串比较（无哈希、无大小写折叠），失败回 `BadUserNameOrPassword` |
| 连接数 | `>= maxConnections` 回 `QuotaExceeded` |
| TLS | `certificate.Export(X509ContentType.Pfx)`、端口 `port + 1`、`Tls12` |
| 事件 | 在 MQTTnet IO 线程触发；回调异常会被 MQTTnet 吞掉，不要依赖异常传播 |
| 控制台日志 | 连接/订阅/消息均有 `Console.WriteLine`，属于既有可观察行为 |

## 代码风格

- Allman 大括号、4 空格缩进；`async` 方法后缀 `Async`；私有字段 `_camelCase`。
- 公开成员写中文 `/// <summary>`；异常消息保持中文原文（调用方可能匹配字符串）。
- 事件参数类型（`ClientConnectedEventArgs` / `ClientDisconnectedEventArgs`）与类同文件，不要拆散。

## 测试约定

- xUnit；命名 `被测方法_场景_预期`；断言失败消息用中文；测试方法必须有中文 `/// <summary>` 与真实 `Assert`。
- 集成用例必须 `finally` 中 `StopAsync`/`Dispose`，避免端口与后台线程泄漏。
- 不要引入外部 Broker 依赖（Mosquitto/EMQX）；需要验证协议行为就用本库的服务器。
- 新增分支优先补：非法 QoS、未启动发布、错误凭据、重复订阅、事件触发顺序。

## 文档与提交

- `README.md` 是唯一对外说明：API 表、行为契约、迁移映射、限制；改动可观察行为时同步更新。
- 提交信息 `<type>: <中文摘要>`，`type` ∈ `feat` / `fix` / `docs` / `chore` / `refactor` / `test`；
  摘要写“为什么”，不复述文件清单。除非用户明确要求，不要自动 `commit` / `push`。

## 绝对不要做

- 不要重新引用 `MewTool` / `MewTool.Mqtt`，也不要把 `MewTool.Mqtt.Test` 之类的样例复制回来。
- 不要升级 TFM、`LangVersion` 或 MQTTnet 版本“顺手现代化”；升级 MQTTnet 等于重写，需要单独立项并回归全部用例。
- 不要把类改名（`MqttClientManager` / `MqttServerManager` 已定名），也不要加 `M_` 前缀。
- 不要用脚本批量改写 `.cs`：中文注释会按 ANSI 写坏。用编辑工具逐文件改，保持 **UTF-8 无 BOM + LF**。
