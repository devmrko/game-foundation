import React, { useEffect, useRef, useState } from "react";
import { createHttpClient, isAppError } from "@devmrko/react-foundation-core";
import { OnlineGomoku } from "./OnlineGomoku";

type Project = {
  id: string;
  name: string;
  genre: string;
  style: string;
  revision: number;
  slots: Record<string, string>;
};
type Asset = {
  id: string;
  projectId: string;
  kind: string;
  name: string;
  prompt: string;
  parentId: string;
  origin: string;
  usage: string;
  width: number;
  height: number;
  hasAlpha: boolean;
  createdAt: string;
};
type Capabilities = {
  image: { connected: boolean; provider: string; model: string; limit: number };
  model3d: { connected: boolean; reason: string };
  story: { connected: boolean; reason: string };
};
type Job = {
  id: string;
  requestId: string;
  name: string;
  prompt: string;
  status: string;
  outcome?: string;
  assetId?: string;
  recoveryRequired?: boolean;
};
const api = createHttpClient({
  baseUrl: new URL("/api/", location.origin).href,
  timeoutMs: 15000,
  auth: {
    prepare: async () => ({
      credentials: "same-origin" as const,
      headers: { "X-Studio-Request": "1" },
    }),
  },
});
const read = <T,>(path: string) =>
  api.request<T>(path, { parse: (v) => v as T });
const write = <T,>(
  path: string,
  body: unknown,
  method: "POST" | "PUT" = "POST",
) => api.request<T>(path, { method, body, parse: (v) => v as T });
const genres = [
  {
    id: "story2d",
    icon: "✦",
    name: "2D 모험",
    description: "캐릭터·장소·대화와 선택",
    detail: "이동·대화·장소 탐색을 하는 2D 모험 키트",
    color: "peach",
  },
  {
    id: "gomoku",
    icon: "●",
    name: "오목",
    description: "같은 기기 또는 친구와 하는 2인 게임",
    detail: "자유룰 · 로컬 2인 / 친구 방",
    color: "mint",
  },
  {
    id: "sports3d",
    icon: "◎",
    name: "3D 골 연습",
    description: "이동·킥·공 물리·시간과 점수",
    detail: "1인 연습 · 기존 3D 소재",
    color: "blue",
  },
];
const roles = {
  player: "플레이어",
  guide: "안내자",
  archivist: "기록관",
  field: "숲",
  lookout: "전망대",
};
const stateLabel: Record<string, string> = {
  QUEUED: "대기 중",
  RUNNING: "생성 중",
  SUCCEEDED: "생성 완료",
  FAILED: "실패",
  CANCELLED: "대기 취소",
  OUTCOME_UNKNOWN: "접수 결과 확인 필요",
  PROVIDER_REJECTED: "서비스에서 요청 거절",
  GENERATION_FAILED: "생성 실패",
  RECOVERED: "게시된 결과 복구됨",
};
function message(error: unknown) {
  return isAppError(error)
    ? error.code === "HTTP_503"
      ? "생성 서비스가 연결되지 않았습니다."
      : error.kind === "conflict"
        ? "다른 변경이 있습니다. 프로젝트를 다시 열어 주세요."
        : error.code === "HTTP_429"
          ? "프로젝트의 생성 요청 한도에 도달했습니다."
          : error.kind === "network"
            ? "제작 서버에 연결할 수 없습니다. 서버 상태를 확인해 주세요."
            : `작업을 완료하지 못했습니다. ${error.requestId ? "요청 " + error.requestId : error.code}`
    : "작업을 완료하지 못했습니다.";
}

export default function App() {
  const [projects, setProjects] = useState<Project[]>([]),
    [project, setProject] = useState<Project | null>(null),
    [caps, setCaps] = useState<Capabilities | null>(null);
  const [page, setPage] = useState("projects"),
    [modal, setModal] = useState(false),
    [error, setError] = useState(""),
    [toast, setToast] = useState(""),
    [busy, setBusy] = useState(false);
  const [assets, setAssets] = useState<Asset[]>([]),
    [jobs, setJobs] = useState<Job[]>([]),
    [selected, setSelected] = useState<Asset | null>(null),
    [allAssets, setAllAssets] = useState(false);
  const [kind, setKind] = useState("character2d"),
    [name, setName] = useState("새 캐릭터"),
    [prompt, setPrompt] = useState(""),
    [role, setRole] = useState("player"),
    [compare, setCompare] = useState(false);
  const [play, setPlay] = useState(false),
    [mode, setMode] = useState("intro"),
    [online, setOnline] = useState(false),
    [reference, setReference] = useState<Asset | null>(null);
  const fileInput = useRef<HTMLInputElement>(null),
    requestKey = useRef(crypto.randomUUID());
  async function attempt(work: () => Promise<void>) {
    setError("");
    setBusy(true);
    try {
      await work();
    } catch (e) {
      setError(message(e));
    } finally {
      setBusy(false);
    }
  }
  async function refresh() {
    setProjects(await read<Project[]>("projects"));
    setCaps(await read<Capabilities>("capabilities"));
  }
  async function refreshContents(p: Project, library = false) {
    setAssets(
      await read<Asset[]>("assets" + (library ? "" : "?project=" + p.id)),
    );
    setJobs(await read<Job[]>(`projects/${p.id}/jobs`));
  }
  useEffect(() => {
    void attempt(refresh);
  }, []);
  useEffect(() => {
    if (!project) return;
    const timer = setInterval(() => {
      void refreshContents(project, allAssets).catch(() => {});
    }, 2500);
    return () => clearInterval(timer);
  }, [project?.id, allAssets]);
  useEffect(() => {
    if (!toast) return;
    const t = setTimeout(() => setToast(""), 5000);
    return () => clearTimeout(t);
  }, [toast]);
  useEffect(() => {
    requestKey.current = crypto.randomUUID();
  }, [prompt, selected?.id, reference?.id, kind, name]);
  useEffect(() => {
    if (!project || !["characters", "worlds"].includes(page)) return;
    const timer = setTimeout(() => {
      void persistDraft().catch((e) => setError(message(e)));
    }, 700);
    return () => clearTimeout(timer);
  }, [name, prompt, selected?.id, reference?.id, kind, page, project?.id]);
  async function open(p: Project) {
    await persistDraft();
    setProject(await read<Project>("projects/" + p.id));
    setPlay(false);
    setMode("intro");
    setOnline(false);
    setPage("overview");
    setSelected(null);
    setReference(null);
    setAllAssets(false);
    await refreshContents(p);
  }
  async function persistDraft() {
    if (project && ["characters", "worlds"].includes(page))
      await write(
        `projects/${project.id}/draft/${kind}`,
        {
          name,
          prompt,
          selectedId: selected?.id ?? "",
          referenceId: reference?.id ?? "",
        },
        "PUT",
      );
  }
  async function goProjects() {
    await persistDraft();
    setProject(null);
    setPage("projects");
    setPlay(false);
    await refresh();
  }
  async function choose(p: string) {
    if (!project) return;
    await persistDraft();
    if (["characters", "worlds"].includes(p)) {
      const k = p === "characters" ? "character2d" : "world2d";
      const draft = await read<{
        name?: string;
        prompt?: string;
        selectedId?: string;
        referenceId?: string;
      }>(`projects/${project.id}/draft/${k}`);
      const library = await read<Asset[]>("assets");
      setKind(k);
      setName(draft.name ?? (p === "characters" ? "새 캐릭터" : "새 장소"));
      setPrompt(draft.prompt ?? "");
      setSelected(library.find((a) => a.id === draft.selectedId) ?? null);
      setReference(library.find((a) => a.id === draft.referenceId) ?? null);
      setRole(p === "characters" ? "player" : "field");
    }
    if (p === "play") setMode("intro");
    setPage(p);
    await refreshContents(project, allAssets);
  }
  function select(asset: Asset) {
    setSelected(asset);
    setKind(asset.kind);
    setName(asset.name);
    setPrompt("");
    setReference(null);
    setCompare(false);
    setRole(asset.kind === "character2d" ? "player" : "field");
  }
  async function generate() {
    if (!project) return;
    await attempt(async () => {
      await write(`projects/${project.id}/generate`, {
        kind,
        name,
        prompt,
        parentId: selected?.id ?? reference?.id ?? "",
        key: requestKey.current,
      });
      requestKey.current = crypto.randomUUID();
      setToast(
        "생성 요청을 저장했습니다. 다른 화면으로 이동해도 작업 상태를 다시 확인할 수 있습니다.",
      );
      await refreshContents(project, allAssets);
    });
  }
  async function importFile(file: File, asReference = false) {
    if (!project) return;
    if (file.size > 16_000_000) {
      setError("16MB 이하 이미지를 골라 주세요.");
      return;
    }
    await attempt(async () => {
      const bytes = await file.arrayBuffer();
      let binary = "";
      new Uint8Array(bytes).forEach((b) => (binary += String.fromCharCode(b)));
      const asset = await write<Asset>(`projects/${project.id}/import`, {
        kind,
        name: file.name.replace(/\.[^.]+$/, ""),
        data: btoa(binary),
        source: "직접 선택한 이미지",
      });
      if (asReference) {
        setReference(asset);
        setSelected(null);
      } else select(asset);
      await refreshContents(project, allAssets);
      setToast(
        asReference
          ? "참조 이미지를 추가했습니다."
          : "이미지를 가져왔습니다. 적용할 역할을 선택해 주세요.",
      );
    });
  }
  async function apply() {
    if (!project || !selected) return;
    await attempt(async () => {
      setProject(
        await write<Project>(`projects/${project.id}/apply`, {
          role,
          assetId: selected.id,
          revision: project.revision,
        }),
      );
      setToast(
        roles[role as keyof typeof roles] +
          "에 적용했습니다. 플레이에서 확인하세요.",
      );
    });
  }
  const parent = assets.find((a) => a.id === selected?.parentId),
    visible = assets.filter((a) => a.kind === kind);
  const active = jobs.filter((j) => ["RUNNING", "QUEUED"].includes(j.status));
  const genre = genres.find((g) => g.id === project?.genre);
  return (
    <div className={"app-shell" + (project && page === "play" && mode === "playing" ? " is-playing" : "")}>
      <aside className="sidebar">
        <button
          className="brand"
          onClick={() => void attempt(goProjects)}
        >
          <span className="brand-mark">G</span>
          <span>
            Game Foundation<small>Studio</small>
          </span>
        </button>
        <button
          className={
            "nav-item " + (!project && page === "projects" ? "active" : "")
          }
          onClick={() => void attempt(goProjects)}
        >
          ▦ <span>프로젝트</span>
        </button>
        {project && (
          <>
            <div className="section-label">{project.name}</div>
            {[
              ["overview", "◈", "개요"],
              ["characters", "♙", "캐릭터"],
              ["worlds", "▧", "배경"],
              ["story", "☷", "이야기"],
              ["play", "▷", "플레이"],
              ["jobs", "◷", "작업 이력"],
            ].map(([p, i, t]) => (
              <button
                key={p}
                aria-label={t}
                title={t}
                className={"nav-item " + (page === p ? "active" : "")}
                onClick={() => void attempt(() => choose(p))}
              >
                {i}
                <span>{t}</span>
                {p === "jobs" && active.length > 0 && (
                  <b className="count">{active.length}</b>
                )}
              </button>
            ))}
          </>
        )}
        <div className="sidebar-bottom">
          <button
            className={"nav-item " + (page === "settings" ? "active" : "")}
            aria-label="생성 서비스"
            title="생성 서비스"
            onClick={() =>
              void attempt(async () => {
                await persistDraft();
                setPage("settings");
              })
            }
          >
            ⚙ <span>생성 서비스</span>
            <i className={caps?.image.connected ? "dot connected" : "dot"} />
          </button>
          <a href="/game/" target="_blank" rel="noreferrer">
            기존 실행 예제 ↗
          </a>
        </div>
      </aside>
      <main>
        <header className="topbar">
          <div className="breadcrumb">
            프로젝트{" "}
            {project && (
              <>
                <span>/</span>
                <b>{project.name}</b>
              </>
            )}
          </div>
          <div className="top-actions">
            {project && (
              <span className="saved">● 저장됨 · v{project.revision}</span>
            )}
            <button className="primary compact" onClick={() => setModal(true)}>
              ＋ 새 프로젝트
            </button>
          </div>
        </header>
        {error && (
          <div role="alert" className="alert">
            {error}
            <button onClick={() => setError("")} aria-label="오류 닫기">
              ×
            </button>
          </div>
        )}
        {toast && (
          <div role="status" className="toast">
            ✓ {toast}
          </div>
        )}
        {page === "projects" && (
          <section className="page">
            <div className="page-title">
              <div>
                <p className="eyebrow">내 작업</p>
                <h1>프로젝트</h1>
                <p>게임을 선택하고 캐릭터·배경·이야기를 만드세요.</p>
              </div>
            </div>
            {!projects.length ? (
              <div className="start-grid">
                {genres.map((g) => (
                  <button
                    className={"starter-card " + g.color}
                    key={g.id}
                    onClick={() => setModal(true)}
                  >
                    <span className="card-art">{g.icon}</span>
                    <h2>{g.name}</h2>
                    <p>{g.description}</p>
                    <small>{g.detail}</small>
                    <b>이 키트로 시작 →</b>
                  </button>
                ))}
              </div>
            ) : (
              <div className="project-grid">
                {projects.map((p) => (
                  <button
                    className="project-card"
                    key={p.id}
                    onClick={() => void attempt(() => open(p))}
                  >
                    <span
                      className={
                        "project-art " +
                        genres.find((g) => g.id === p.genre)?.color
                      }
                    >
                      {genres.find((g) => g.id === p.genre)?.icon}
                    </span>
                    <div>
                      <small>
                        {genres.find((g) => g.id === p.genre)?.name}
                      </small>
                      <h2>{p.name}</h2>
                      <p>저장 버전 {p.revision}</p>
                    </div>
                  </button>
                ))}
              </div>
            )}
            <div className="support-note">
              현재 키트: 2D 모험 · 로컬 오목 · 3D 골 연습. 온라인은 오목
              친구 방부터 제공합니다. 다른 장르의 온라인은 연결 전입니다.
            </div>
          </section>
        )}
        {project && page === "overview" && (
          <section className="page">
            <p className="eyebrow">{genre?.name}</p>
            <div className="page-title">
              <div>
                <h1>{project.name}</h1>
                <p>{genre?.detail}</p>
              </div>
              <button
                onClick={() =>
                  void attempt(async () => {
                    const p = await write<Project>(
                      `projects/${project.id}/copy`,
                      {},
                    );
                    await refresh();
                    await open(p);
                  })
                }
              >
                프로젝트 복사
              </button>
            </div>
            <div className="journey">
              {[
                ["01", "캐릭터", "인물의 외형과 역할", "characters"],
                ["02", "배경", "장소의 구도와 분위기", "worlds"],
                ["03", "이야기", "대화·선택과 진행", "story"],
                ["04", "플레이", "적용 결과와 게임 흐름", "play"],
              ].map(([n, t, d, p]) => (
                <button key={p} onClick={() => void attempt(() => choose(p))}>
                  <small>{n}</small>
                  <h2>{t}</h2>
                  <p>{d}</p>
                  <span>열기 →</span>
                </button>
              ))}
            </div>
            <ProjectSettings
              project={project}
              busy={busy}
              save={(p) =>
                attempt(async () => {
                  setProject(
                    await write<Project>("projects/" + project.id, p, "PUT"),
                  );
                  setToast("프로젝트 설정을 저장했습니다.");
                })
              }
            />
            {project.genre === "story2d" && (
              <button
                onClick={() =>
                  void attempt(async () => {
                    const result = await write<{ url: string }>(
                      `projects/${project.id}/export`,
                      {},
                    );
                    location.assign(result.url);
                    setToast("독립 Godot 프로젝트를 내보냈습니다.");
                  })
                }
              >
                Godot 프로젝트 내보내기 ↓
              </button>
            )}
            <h2 className="section-heading">적용한 소재</h2>
            <div className="applied-grid">
              {Object.entries(roles).map(([id, label]) => (
                <div className="applied-card" key={id}>
                  {project.slots[id] ? (
                    <img
                      src={"/api/assets/" + project.slots[id] + "/image"}
                      alt={label}
                    />
                  ) : (
                    <span className="unset">
                      {id === "player" || id === "guide" || id === "archivist" ? "♙" : "▧"}
                    </span>
                  )}
                  <div>
                    <b>{label}</b>
                    <small>
                      {project.slots[id] ? "선택한 버전 적용 중" : "기본 소재"}
                    </small>
                  </div>
                </div>
              ))}
            </div>
          </section>
        )}
        {project && ["characters", "worlds"].includes(page) && (
          <section className="page asset-page">
            <div className="page-title">
              <div>
                <p className="eyebrow">
                  {page === "characters" ? "인물" : "장소"} 제작
                </p>
                <h1>{page === "characters" ? "캐릭터" : "배경"}</h1>
                <p>
                  {kind === "character2d"
                    ? "현재 출력: 투명 배경의 정적 2D 캐릭터. 보행 애니메이션은 별도 제작이 필요합니다."
                    : "현재 출력: 2D 모험의 배경 그림. 이동·충돌이 있는 맵과 구분됩니다."}
                </p>
              </div>
              <button
                onClick={() => {
                  setSelected(null);
                  setReference(null);
                  setPrompt("");
                  setName(kind === "character2d" ? "새 캐릭터" : "새 장소");
                }}
              >
                ＋ 새로 만들기
              </button>
            </div>
            {project.genre !== "story2d" && (
              <div className="notice">
                소재를 만들어 보관할 수 있습니다. 현재 게임 적용은 2D 모험
                키트에서 지원합니다.
              </div>
            )}
            <div className="asset-workspace">
              <div className="asset-library">
                <div className="library-toolbar">
                  <b>소재와 버전</b>
                  <label>
                    <input
                      type="checkbox"
                      checked={allAssets}
                      onChange={(e) => {
                        setAllAssets(e.target.checked);
                        void attempt(() =>
                          refreshContents(project, e.target.checked),
                        );
                      }}
                    />{" "}
                    전체 프로젝트
                  </label>
                </div>
                <div className="asset-grid">
                  {visible.map((a) => (
                    <button
                      key={a.id}
                      className={
                        "asset-card " +
                        (a.id === selected?.id ? "selected" : "")
                      }
                      onClick={() => select(a)}
                    >
                      <div className="thumb checker">
                        <img
                          src={"/api/assets/" + a.id + "/image"}
                          alt={a.name}
                        />
                      </div>
                      <b>{a.name}</b>
                      <small>
                        {a.parentId ? "수정 버전" : "원본"} ·{" "}
                        {a.origin.startsWith("사용자") ? "가져옴" : "AI 생성"}
                      </small>
                    </button>
                  ))}
                </div>
                {!visible.length && (
                  <div className="library-empty">
                    만든 소재가 없습니다.
                    <br />
                    설명을 입력해 생성하거나
                    <br />
                    이미지를 가져오세요.
                  </div>
                )}
                <button
                  className="wide"
                  onClick={() => fileInput.current?.click()}
                >
                  이미지 가져오기
                </button>
                <input
                  hidden
                  ref={fileInput}
                  type="file"
                  accept="image/png,image/jpeg"
                  onChange={(e) => {
                    const f = e.target.files?.[0];
                    if (f) void importFile(f);
                    e.target.value = "";
                  }}
                />
              </div>
              <div className="asset-detail">
                <div className="viewer-top">
                  <b>
                    {selected?.name ??
                      reference?.name ??
                      "새 " + (kind === "character2d" ? "캐릭터" : "배경")}
                  </b>
                  <div>
                    {selected && parent && (
                      <label>
                        <input
                          type="checkbox"
                          checked={compare}
                          onChange={(e) => setCompare(e.target.checked)}
                        />{" "}
                        이전 버전 비교
                      </label>
                    )}
                    <span className="badge">2D</span>
                  </div>
                </div>
                <div
                  className={
                    "viewer checker " + (compare && parent ? "comparison" : "")
                  }
                >
                  {compare && parent && (
                    <figure>
                      <img
                        src={"/api/assets/" + parent.id + "/image"}
                        alt="이전 버전"
                      />
                      <figcaption>이전 버전</figcaption>
                    </figure>
                  )}
                  {selected || reference ? (
                    <figure>
                      <img
                        src={
                          "/api/assets/" +
                          (selected ?? reference)!.id +
                          "/image"
                        }
                        alt={(selected ?? reference)!.name}
                      />
                      <figcaption>
                        {selected ? "선택한 버전" : "참조 이미지"}
                      </figcaption>
                    </figure>
                  ) : (
                    <div className="viewer-empty">
                      <span>{kind === "character2d" ? "♙" : "▧"}</span>
                      <h2>
                        {kind === "character2d"
                          ? "어떤 인물을 만들까요?"
                          : "어떤 장소를 만들까요?"}
                      </h2>
                      <p>
                        {kind === "character2d"
                          ? "외형·복장·표정과 역할을 설명하세요."
                          : "장소·시간·분위기와 시점을 설명하세요."}
                      </p>
                    </div>
                  )}
                </div>
                {selected && (
                  <div className="apply-bar">
                    <div>
                      <b>
                        {selected.width} × {selected.height}
                      </b>
                      <small>
                        {selected.hasAlpha
                          ? "알파 채널 있음"
                          : "알파 채널 없음"}{" "}
                        · {selected.origin}
                      </small>
                    </div>
                    <select
                      aria-label="적용할 역할"
                      value={role}
                      onChange={(e) => setRole(e.target.value)}
                    >
                      {Object.entries(roles)
                        .filter(([r]) =>
                          kind === "character2d"
                            ? ["player", "guide", "archivist"].includes(r)
                            : ["field", "lookout"].includes(r),
                        )
                        .map(([id, label]) => (
                          <option value={id} key={id}>
                            {label}
                          </option>
                        ))}
                    </select>
                    <button
                      className="primary"
                      disabled={
                        busy ||
                        project.genre !== "story2d" ||
                        project.slots[role] === selected.id
                      }
                      onClick={() => void apply()}
                    >
                      {project.slots[role] === selected.id
                        ? "적용 중"
                        : "게임에 적용"}
                    </button>
                  </div>
                )}
                <div className="prompt-area">
                  <label className="field">
                    표시 이름
                    <input
                      value={name}
                      maxLength={80}
                      onChange={(e) => setName(e.target.value)}
                    />
                  </label>
                  <label className="field">
                    {selected ? "이 버전에서 바꿀 내용" : "만들고 싶은 모습"}
                    <textarea
                      value={prompt}
                      maxLength={2500}
                      onChange={(e) => setPrompt(e.target.value)}
                      placeholder={
                        selected
                          ? "예: 얼굴과 헤어스타일은 유지하고 외투만 남색으로 바꿔 주세요."
                          : kind === "character2d"
                            ? "예: 작은 가죽 가방을 멘 젊은 탐험가. 남색 외투, 짧은 검은 머리, 차분한 표정."
                            : "예: 해 질 무렵의 숲속 우체국. 따뜻한 창문 불빛, 왼쪽에 오솔길, 전경은 비워 주세요."
                      }
                    />
                  </label>
                  {!selected && (
                    <label className="reference-upload">
                      ＋ 참조 이미지
                      <input
                        type="file"
                        accept="image/png,image/jpeg"
                        hidden
                        onChange={(e) => {
                          const f = e.target.files?.[0];
                          if (f) void importFile(f, true);
                          e.target.value = "";
                        }}
                      />
                    </label>
                  )}
                  <div className="prompt-footer">
                    <div>
                      <small>
                        {caps?.image.connected
                          ? `${caps.image.provider} · ${caps.image.model}`
                          : "이미지 생성 서비스 미연결"}
                      </small>
                      <small>
                        프로젝트 스타일 적용 · 1회 1장 · 비용은 공급자에서 청구
                      </small>
                    </div>
                    <button
                      className="primary"
                      disabled={
                        busy ||
                        !prompt.trim() ||
                        !name.trim() ||
                        !caps?.image.connected
                      }
                      onClick={() => void generate()}
                    >
                      {busy ? "요청 중…" : selected ? "수정 버전 생성" : "생성"}
                    </button>
                  </div>
                  {!caps?.image.connected && (
                    <button
                      className="text-button"
                      onClick={() =>
                        void attempt(async () => {
                          await persistDraft();
                          setPage("settings");
                        })
                      }
                    >
                      생성 서비스 연결 상태 보기 →
                    </button>
                  )}
                  {selected && (
                    <details>
                      <summary>이 버전의 설명과 출처</summary>
                      <p className="preserve">{selected.prompt}</p>
                      <small>
                        {selected.origin} ·{" "}
                        {new Date(selected.createdAt).toLocaleString("ko-KR")}
                      </small>
                    </details>
                  )}
                </div>
              </div>
            </div>
          </section>
        )}
        {page === "settings" && (
          <section className="page">
            <p className="eyebrow">연결</p>
            <h1>생성 서비스</h1>
            <p>
              서비스 키는 제작 서버에 보관합니다. 브라우저에 입력하거나 게임에
              포함하지 않습니다.
            </p>
            <div className="service-grid">
              {[
                [
                  "2D 이미지 · 생성과 수정",
                  caps?.image.connected,
                  `OpenAI · ${caps?.image.model ?? ""}`,
                ],
                ["3D 모델 · 골격과 동작", false, "Meshy 연결 전"],
                ["이야기 자연어 초안", false, "연결 전"],
              ].map(([title, on, detail]) => (
                <article className="service-card" key={String(title)}>
                  <span className={"status-pill " + (on ? "ok" : "")}>
                    {on ? "설정됨 · 생성 검증 전" : "미연결"}
                  </span>
                  <h2>{title}</h2>
                  <p>{detail}</p>
                </article>
              ))}
            </div>
            <div className="settings-panel">
              <h2>서버 설정</h2>
              <p>
                이미지 생성은 서버 환경의 <code>OPENAI_API_KEY</code>와{" "}
                <code>STUDIO_IMAGE_MODEL</code>을 사용합니다. OpenAI 호환
                서비스는 <code>OPENAI_BASE_URL</code>도 지정합니다.
              </p>
              <p>
                프로젝트당 생성 요청 한도: {caps?.image.limit ?? "—"}회.
                실패·접수 불명 요청도 한도에 포함합니다. 금액은 모델·규격에 따라
                달라지며 현재 청구액은 연동하지 않았습니다.
              </p>
              <button onClick={() => void attempt(refresh)}>
                연결 상태 새로고침
              </button>
            </div>
          </section>
        )}
        {project && page === "jobs" && (
          <section className="page">
            <p className="eyebrow">프로젝트 기록</p>
            <h1>생성 작업</h1>
            <p>
              생성 결과는 자동 적용되지 않습니다. 완료한 소재를 열어 적용할
              버전을 선택하세요.
            </p>
            <div className="job-list">
              {jobs.map((j) => (
                <article className="job-row" key={j.id}>
                  <div className="job-icon">
                    {j.status === "SUCCEEDED"
                      ? "✓"
                      : j.status === "RUNNING"
                        ? "◌"
                        : "◷"}
                  </div>
                  <div>
                    <b>{j.name}</b>
                    <p>{j.prompt.split("\n")[0]}</p>
                    <small>
                      {j.recoveryRequired && !j.assetId
                        ? "원격 접수 결과 확인 필요 · 자동 재요청 안 함"
                        : (stateLabel[
                            j.outcome && j.outcome !== "QUEUED"
                              ? j.outcome
                              : j.status
                          ] ?? j.status)}
                    </small>
                  </div>
                  {j.assetId && (
                    <button
                      onClick={() => {
                        const a = assets.find((a) => a.id === j.assetId);
                        if (a) {
                          setPage(
                            a.kind === "character2d" ? "characters" : "worlds",
                          );
                          select(a);
                        }
                      }}
                    >
                      결과 열기
                    </button>
                  )}
                  {["QUEUED", "RUNNING"].includes(j.status) && (
                    <button
                      onClick={() =>
                        void attempt(async () => {
                          const r = await write<{ message: string }>(
                            "jobs/" + j.id + "/cancel",
                            {},
                          );
                          setToast(r.message);
                          await refreshContents(project, allAssets);
                        })
                      }
                    >
                      {j.status === "QUEUED" ? "대기 취소" : "취소 가능 여부"}
                    </button>
                  )}
                </article>
              ))}
              {!jobs.length && (
                <div className="empty-panel">생성 작업이 없습니다.</div>
              )}
            </div>
          </section>
        )}
        {project && page === "story" && (
          <section className="page">
            <p className="eyebrow">이야기</p>
            <h1>숲의 편지</h1>
            <div className="notice">
              현재는 기본 이야기의 플레이를 제공합니다. 자연어 이야기 생성·분기
              편집은 연결 전입니다.
            </div>
            <div className="story-flow">
              <article>
                <small>01 · 숲</small>
                <h2>편지 받기</h2>
                <p>안내자와 대화하고 편지를 받을지 선택합니다.</p>
              </article>
              <span>→</span>
              <article>
                <small>02 · 전망대</small>
                <h2>기록관 찾기</h2>
                <p>편지를 받은 상태에서 다음 장소로 이동합니다.</p>
              </article>
              <span>→</span>
              <article>
                <small>03 · 완료</small>
                <h2>편지 전달</h2>
                <p>기록관에게 편지를 전달하고 결과를 확인합니다.</p>
              </article>
            </div>
            <button
              className="primary"
              onClick={() => {
                setPage("play");
                setMode("intro");
              }}
            >
              적용한 소재로 플레이 →
            </button>
          </section>
        )}
        {project && page === "play" && (
          <section className="page play-page">
            <p className="eyebrow">실행</p>
            <h1>{project.name}</h1>
            {mode === "intro" ? (
              <div className="game-intro">
                <span className={"game-symbol " + genre?.color}>
                  {genre?.icon}
                </span>
                <h2>{genre?.name}</h2>
                <p>{genre?.description}</p>
                <div className="mode-options">
                  <button
                    className={!online ? "selected" : ""}
                    onClick={() => setOnline(false)}
                  >
                    {project.genre === "gomoku"
                      ? "같은 기기 2인"
                      : "싱글 플레이"}
                  </button>
                  <button
                    className={online ? "selected" : ""}
                    disabled={project.genre !== "gomoku"}
                    onClick={() => setOnline(true)}
                  >
                    {project.genre === "gomoku"
                      ? "친구와 온라인"
                      : "온라인 · 연결 전"}
                  </button>
                </div>
                <div className="controls-note">
                  {project.genre === "story2d"
                    ? "WASD / 방향키 이동 · 가까이에서 E · 대화 선택은 숫자키/클릭 · 단일 선택 E · Esc 일시정지"
                    : project.genre === "gomoku"
                      ? "흑부터 번갈아 빈칸을 선택합니다. 다섯 돌을 먼저 연결하면 승리합니다."
                      : "WASD / 방향키 이동 · J 킥 · Esc 일시정지. 90초 동안 골을 노리세요."}
                </div>
                <button
                  className="primary large"
                  onClick={() => {
                    setMode("playing");
                    setPlay(true);
                  }}
                >
                  플레이 시작
                </button>
              </div>
            ) : online && project.genre === "gomoku" ? (
              <OnlineGomoku
                project={project.id}
                leave={() => {
                  setMode("intro");
                  setPlay(false);
                }}
              />
            ) : (
              <>
                <div className="player-toolbar">
                  <button
                    onClick={() => {
                      setPlay(false);
                      setMode("intro");
                    }}
                  >
                    ← 모드 선택
                  </button>
                  <span>게임 화면을 클릭한 뒤 조작하세요.</span>
                  <button
                    onClick={() => {
                      setPlay(false);
                      setTimeout(() => setPlay(true), 50);
                    }}
                  >
                    다시 시작
                  </button>
                </div>
                {play && (
                  <iframe
                    title={project.name + " 게임"}
                    className="game-frame"
                    onLoad={(event) => event.currentTarget.focus()}
                    allow="autoplay; fullscreen"
                    src={
                      project.genre === "story2d"
                        ? `/game/?studio=${project.id}&api=${encodeURIComponent(location.origin)}`
                        : `/game/?kit=${project.genre}&project=${project.id}`
                    }
                  />
                )}
              </>
            )}
          </section>
        )}
      </main>
      {modal && (
        <NewProject
          busy={busy}
          close={() => setModal(false)}
          create={(body) =>
            attempt(async () => {
              const p = await write<Project>("projects", body);
              setModal(false);
              await refresh();
              await open(p);
            })
          }
        />
      )}
    </div>
  );
}
function ProjectSettings({
  project,
  busy,
  save,
}: {
  project: Project;
  busy: boolean;
  save: (p: Project) => Promise<void>;
}) {
  const [p, setP] = useState(project);
  useEffect(() => setP(project), [project]);
  return (
    <form
      className="settings-panel"
      onSubmit={(e) => {
        e.preventDefault();
        void save(p);
      }}
    >
      <h2>프로젝트 설정</h2>
      <div className="two-fields">
        <label className="field">
          프로젝트 이름
          <input
            required
            maxLength={80}
            value={p.name}
            onChange={(e) => setP({ ...p, name: e.target.value })}
          />
        </label>
        <label className="field">
          공통 미술 방향
          <input
            required
            maxLength={1200}
            value={p.style}
            onChange={(e) => setP({ ...p, style: e.target.value })}
          />
        </label>
      </div>
      <button
        disabled={
          busy || (p.name === project.name && p.style === project.style)
        }
      >
        설정 저장
      </button>
    </form>
  );
}
function NewProject({
  busy,
  close,
  create,
}: {
  busy: boolean;
  close: () => void;
  create: (p: { name: string; genre: string }) => Promise<void>;
}) {
  const [name, setName] = useState(""),
    [genre, setGenre] = useState("story2d");
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    ref.current?.showModal();
  }, []);
  return (
    <dialog ref={ref} onCancel={close}>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          void create({ name, genre });
        }}
      >
        <div className="dialog-title">
          <h2>새 프로젝트</h2>
          <button type="button" onClick={close} aria-label="닫기">
            ×
          </button>
        </div>
        <label className="field">
          프로젝트 이름
          <input
            autoFocus
            required
            maxLength={80}
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="예: 숲속 우체국"
          />
        </label>
        <fieldset>
          <legend>시작할 게임 키트</legend>
          {genres.map((g) => (
            <label
              className={"genre-option " + (genre === g.id ? "selected" : "")}
              key={g.id}
            >
              <input
                type="radio"
                name="genre"
                value={g.id}
                checked={genre === g.id}
                onChange={() => setGenre(g.id)}
              />
              <span>
                <b>{g.name}</b>
                <small>{g.detail}</small>
              </span>
            </label>
          ))}
        </fieldset>
        <div className="dialog-actions">
          <button type="button" onClick={close}>
            취소
          </button>
          <button className="primary" disabled={busy || !name.trim()}>
            프로젝트 만들기
          </button>
        </div>
      </form>
    </dialog>
  );
}
