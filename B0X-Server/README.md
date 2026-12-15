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

