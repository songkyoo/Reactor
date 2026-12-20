# Reactor R3

`ObservableStore`는 Reactor의 상태와 이펙트를 R3 스트림으로 제공합니다. 상태 구독자는 구독할 때 현재 값을 받고 이후 커밋을 관찰합니다. 이펙트는 발생 시점의 구독자에게만 전달됩니다.

## Unity 설치

1. Unity 6.0 이상에서 [Reactor](https://github.com/songkyoo/Reactor/tree/main/Unity/Packages/com.macaron-games.reactor)와 NuGet의 `R3`를 먼저 설치합니다.
2. Package Manager의 **Install package from git URL**에 아래 주소를 입력합니다. 코어와 확장은 같은 버전을 사용합니다.
3. 사용자 어셈블리에 `Macaron.Reactor`와 `Macaron.Reactor.R3` 참조를 추가합니다. **Override References**를 사용하는 경우 `R3.dll`도 추가합니다.

```text
https://github.com/songkyoo/Reactor.git?path=/Unity/Packages/com.macaron-games.reactor.r3
```

## 상태 구독

```csharp
using Macaron.Reactor;
using R3;
using UnityEngine;

using var store = new ObservableStore<int, int>(
    update: (count, delta) => TransitionResult<int>.Commit(count + delta),
    initialState: 0
);

using var subscription = store.State.Subscribe(count => Debug.Log(count));
store.Dispatch(2);
```

위 코드를 메서드 안에서 실행하면 초기 상태 `0`과 커밋된 상태 `2`가 차례로 기록됩니다. 구독과 Store의 수명은 `using` 범위가 끝날 때까지입니다.
