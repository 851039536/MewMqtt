# MewMqtt.Sample

`MewMqtt` 的最小控制台演示：默认启动本地嵌入式 Broker（`localhost:1883`，`user1/1234`），
回车退出；把 `Program.cs` 里的调用换成 `ClientRun()` 即可演示客户端连接、订阅与发布。

## 运行

```bash
dotnet run --project samples/MewMqtt.Sample
```

> 默认 1883 端口被占用时，改 `MqttTest.Port`（服务端与客户端要一致）。
> 该工程为 net48 控制台，只用于演示，不参与打包。
