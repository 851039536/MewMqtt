using MewMqtt.Sample;

await MqttTest.ServerRun();

// 想验证客户端，先另开一个进程跑服务端（或本进程先启动服务器），再取消下一行注释：
// await MqttTest.ClientRun();
