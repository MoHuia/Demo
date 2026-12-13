using System;
using UnityEngine.Events;

// 状态管理器的对外信号。动画通常订阅 onChange，进入和退出事件还会附带具体状态类型。
[Serializable]
public class EntityStateManagerEvents
{
    // 新状态进入完毕后触发，动画可在这时读取新状态及其配置。
    public UnityEvent onChange = new UnityEvent();

    // 进入某个状态时触发，附带新状态的具体类型。
    public UnityEvent<Type> onEnter = new UnityEvent<Type>();

    // 退出某个状态时触发，附带旧状态的具体类型。
    public UnityEvent<Type> onExit = new UnityEvent<Type>();
}
