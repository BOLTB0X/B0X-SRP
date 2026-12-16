# B0X-Server

간단한 TCP 소켓 연습용 서버

플레이어 펀치·킥·허리케인 킥이 NPC를 맞혔는지와 NPC 공격이 플레이어를 맞혔는지를 서버가 계산하고 체력 결과를 반환

## 실행

저장소 루트에서:

```sh
dotnet run --project B0X-Server
```

```sh
lsof -nP -iTCP:5050 -sTCP:LISTEN
```

```sh
kill PID
```

```sh
dotnet run --project B0X-Server
```

## 서버 코드 구성

- `Program.cs`: localhost TCP 수신, JSON 요청/응답, 공격 종류별 분기
- `PlayerAttackHandler.cs`: 플레이어 펀치·킥·허리케인 킥이 NPC에 적중하는지 판정하고 NPC 체력을 계산
- `NpcAttackHandler.cs`: NPC 공격이 플레이어에 적중하는지 판정하고 플레이어 체력을 계산
- `ClientSession.cs`: 연결별 체력과 쿨다운 저장
- `ServerProtocol.cs`: 요청과 응답 데이터 형식

클라이언트 Unity Console에는 JSON 요청 크기(UTF-8 바이트), 왕복 시간, 서버 처리 시간이 기록

왕복 시간은 클라이언트가 요청을 쓰기 시작해 응답 줄을 받을 때까지이고, 서버 처리 시간은 JSON 해석과 판정 처리에 걸린 시간

[B0X-NET] 로그의 `remaining`은 왕복 시간에서 서버 처리 시간을 뺀 값으로, 전송 및 양쪽의 I/O 시간을 포함하며 순수 네트워크 지연만을 뜻하지는 않음. `[B0X-SERVER-LATENCY]`는 서버 콘솔의 처리 시간 로그.

전투/피격 진단은 Unity Console에서 `[B0X-HIT-ANIM]`(피격 애니메이션 트리거), `[B0X-MOVE-HIT]`(피격 리액션 중 이동 입력)으로 확인
