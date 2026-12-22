import React, { useEffect, useRef, useState } from "react";
type Room = {
  type: "state";
  code: string;
  you: string;
  phase: string;
  sequence: number;
  round: number;
  score: Record<string, number>;
  players: Record<string, { connected: boolean; ready: boolean }>;
  game: {
    revision: number;
    state: {
      size: number;
      board: number[];
      turn: string;
      winner: string;
      finished: boolean;
      moves: unknown[];
    };
  };
  chat: { seat: string; text: string }[];
};
const names: Record<string, string> = { black: "흑", white: "백" };
export function OnlineGomoku({
  project,
  leave,
}: {
  project: string;
  leave: () => void;
}) {
  const [status, setStatus] = useState("서버에 연결 중…"),
    [room, setRoom] = useState<Room | null>(null),
    [code, setCode] = useState(""),
    [error, setError] = useState(""),
    [chat, setChat] = useState(""),
    [zoom, setZoom] = useState(false);
  const socket = useRef<WebSocket | null>(null),
    alive = useRef(true),
    latest = useRef<Room | null>(null),
    retry = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const storageKey = "gf-room-" + project;
  function send(body: unknown) {
    if (socket.current?.readyState !== WebSocket.OPEN) {
      setError("연결을 복구하는 동안 잠시 기다려 주세요.");
      return;
    }
    socket.current.send(JSON.stringify(body));
  }
  useEffect(() => {
    let live = true;
    function connect() {
      if (!live) return;
      const ws = new WebSocket(
        `${location.protocol === "https:" ? "wss:" : "ws:"}//${location.host}/rooms`,
      );
      socket.current = ws;
      ws.onopen = () => {
        setStatus("연결됨");
        setError("");
        try {
          const saved = sessionStorage.getItem(storageKey);
          if (saved)
            ws.send(JSON.stringify({ type: "resume", ...JSON.parse(saved) }));
        } catch {
          setError("재접속 정보를 읽지 못했습니다.");
        }
      };
      ws.onmessage = (event) => {
        if (!live) return;
        try {
          const data = JSON.parse(event.data);
          if (data.type === "welcome") {
            sessionStorage.setItem(
              storageKey,
              JSON.stringify({ code: data.code, token: data.token }),
            );
            setCode(data.code);
          }
          if (data.type === "state") {
            const previous = latest.current;
            if (
              previous &&
              previous.code === data.code &&
              previous.sequence >= data.sequence
            )
              return;
            latest.current = data;
            setRoom(data);
            setError("");
          }
          if (data.type === "error") setError(data.message);
          if (data.type === "left") {
            sessionStorage.removeItem(storageKey);
            latest.current = null;
            setRoom(null);
            leave();
          }
        } catch {
          setError("서버 응답을 읽지 못했습니다.");
        }
      };
      ws.onclose = () => {
        if (!live) return;
        setStatus("연결 끊김 · 재접속 중…");
        retry.current = setTimeout(connect, 1500);
      };
      ws.onerror = () => setError("게임 서버에 연결하지 못했습니다.");
    }
    connect();
    return () => {
      live = false;
      clearTimeout(retry.current);
      socket.current?.close();
    };
  }, [project]);
  function exit() {
    if (!room) {
      sessionStorage.removeItem(storageKey);
      leave();
      return;
    }
    if (socket.current?.readyState !== WebSocket.OPEN) {
      setError("연결을 복구한 뒤 다시 나가기를 눌러 주세요.");
      return;
    }
    send({ type: "leave" });
    setStatus("방에서 나가는 중…");
  }
  const state = room?.game.state,
    both = room?.players.black?.connected && room?.players.white?.connected,
    playing = room?.phase === "playing";
  const result =
    room?.phase === "finished"
      ? state?.winner
        ? names[state.winner] + " 승리"
        : "무승부"
      : room?.phase === "abandoned"
        ? "상대가 대국에서 나갔습니다."
        : "";
  return (
    <div className="online-game">
      <div className="online-header">
        <div>
          <span className="status-pill ok">{status}</span>
          <h2>{room ? "방 " + room.code : "친구와 오목"}</h2>
        </div>
        <button onClick={exit}>방 나가기</button>
      </div>
      {error && (
        <div className="notice" role="alert">
          {error}
        </div>
      )}
      {!room ? (
        <div className="room-entry">
          <p>
            방을 만들고 초대 코드를 전달하거나, 친구가 보낸 코드로 참가하세요.
          </p>
          <button
            className="primary"
            onClick={() => send({ type: "create" })}
            disabled={status !== "연결됨"}
          >
            새 방 만들기
          </button>
          <form
            onSubmit={(e) => {
              e.preventDefault();
              send({ type: "join", code: code.trim().toUpperCase() });
            }}
          >
            <label className="field">
              방 코드
              <input
                value={code}
                maxLength={8}
                onChange={(e) => setCode(e.target.value.toUpperCase())}
                placeholder="8자리 코드"
              />
            </label>
            <button disabled={!code.trim() || status !== "연결됨"}>참가</button>
          </form>
          <small>
            방이 종료되었거나 재접속 정보가 맞지 않으면{" "}
            <button
              className="text-button"
              onClick={() => {
                sessionStorage.removeItem(storageKey);
                setCode("");
                setError("");
              }}
            >
              이전 참가 정보 지우기
            </button>
          </small>
        </div>
      ) : (
        <>
          <div className="room-players">
            {["black", "white"].map((seat) => (
              <div key={seat} className={seat === room.you ? "mine" : ""}>
                <span className={"stone-dot " + seat} />
                <b>
                  {names[seat]}
                  {seat === room.you ? " · 나" : ""}
                </b>
                <small>
                  {room.players[seat]
                    ? room.players[seat].connected
                      ? room.players[seat].ready
                        ? "준비 완료"
                        : "연결됨"
                      : "재접속 대기"
                    : "참가 대기"}
                </small>
                <span>{room.score[seat]}승</span>
              </div>
            ))}
          </div>
          <div className="match-status">
            <b>
              {result ||
                (!both
                  ? "상대 연결을 기다리는 중"
                  : playing
                    ? names[state!.turn] +
                      " 차례 · " +
                      state!.moves.length +
                      "수"
                    : "두 사람이 준비하면 시작합니다.")}
            </b>
            {!playing && (
              <button
                className="primary"
                onClick={() => send({ type: "ready" })}
              >
                {room.players[room.you].ready
                  ? "준비 취소"
                  : result
                    ? "재대전 준비"
                    : "준비 완료"}
              </button>
            )}
            <button onClick={() => setZoom(!zoom)}>
              {zoom ? "보드 축소" : "보드 확대"}
            </button>
          </div>
          <div className="online-columns">
            <div className="board-scroll">
              <div
                className={"online-board " + (zoom ? "zoom" : "")}
                style={{ gridTemplateColumns: `repeat(${state!.size},1fr)` }}
              >
                {state!.board.map((stone, index) => (
                  <button
                    key={index}
                    aria-label={`${Math.floor(index / state!.size) + 1}행 ${(index % state!.size) + 1}열 ${stone === 1 ? "흑" : stone === 2 ? "백" : "빈칸"}`}
                    disabled={
                      Boolean(stone) ||
                      !playing ||
                      !both ||
                      state!.turn !== room.you ||
                      status !== "연결됨"
                    }
                    onClick={() =>
                      send({
                        type: "command",
                        round: room.round,
                        revision: room.game.revision,
                        command: {
                          type: "place",
                          x: index % state!.size,
                          y: Math.floor(index / state!.size),
                        },
                      })
                    }
                  >
                    {stone !== 0 && (
                      <span
                        className={
                          "board-stone " + (stone === 1 ? "black" : "white")
                        }
                      />
                    )}
                  </button>
                ))}
              </div>
            </div>
            <section className="room-chat">
              <h3>방 채팅</h3>
              <div className="chat-log" role="log" aria-live="polite">
                {room.chat.map((line, index) => (
                  <p key={index}>
                    <b>{names[line.seat]}</b> {line.text}
                  </p>
                ))}
                {!room.chat.length && (
                  <small>이 방의 두 참가자에게만 표시됩니다.</small>
                )}
              </div>
              <form
                onSubmit={(e) => {
                  e.preventDefault();
                  if (chat.trim()) {
                    send({ type: "chat", text: chat });
                    setChat("");
                  }
                }}
              >
                <input
                  aria-label="채팅 입력"
                  value={chat}
                  maxLength={200}
                  onChange={(e) => setChat(e.target.value)}
                  placeholder="메시지"
                />
                <button disabled={!chat.trim()}>전송</button>
              </form>
            </section>
          </div>
          <p className="support-note">
            서버 판정 · 자유룰 15×15 · 다섯 돌 연결 · {room.round}번째 대국.
            서버 재시작 시 방과 기록은 종료됩니다.
          </p>
        </>
      )}
    </div>
  );
}
