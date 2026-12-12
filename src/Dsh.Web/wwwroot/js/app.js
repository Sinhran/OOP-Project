"use strict";

const $ = (sel, root = document) => root.querySelector(sel);
const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];

const FISH_PATH =
  "M22.9168 1.43018C22.6713 1.31018 22.5658 1.53918 22.4223 1.65519C22.3733 1.69269 22.3318 1.74169 22.2903 1.78669C21.9317 2.1697 21.5127 2.42121 20.9657 2.39121C20.1657 2.34621 19.4827 2.59771 18.8787 3.20973C18.7502 2.45521 18.3236 2.0047 17.6746 1.71569C17.3351 1.56568 16.9916 1.41518 16.7536 1.08867C16.5876 0.856163 16.5421 0.597155 16.4591 0.341647C16.4061 0.187643 16.3536 0.0301382 16.1761 0.00363739C15.9836 -0.0263635 15.9081 0.135141 15.8326 0.270145C15.5306 0.822162 15.4136 1.43018 15.4251 2.0462C15.4516 3.43174 16.0366 4.53527 17.1991 5.3203C17.3311 5.4103 17.3651 5.5003 17.3236 5.63181C17.2441 5.90231 17.1501 6.16482 17.0671 6.43533C17.0141 6.60784 16.9351 6.64584 16.7501 6.57033C16.1121 6.30383 15.5611 5.90931 15.074 5.4328C14.2475 4.63328 13.5 3.75075 12.568 3.05973C12.349 2.89822 12.13 2.74822 11.9034 2.60522C10.9524 1.68169 12.028 0.923165 12.277 0.833162C12.5375 0.739159 12.3675 0.41615 11.5259 0.42015C10.6844 0.42365 9.91439 0.705658 8.93286 1.08117C8.78935 1.13767 8.63835 1.17867 8.48384 1.21267C7.59332 1.04367 6.66829 1.00617 5.70226 1.11517C3.88321 1.31768 2.43016 2.1777 1.36213 3.64575C0.0790928 5.4103 -0.222916 7.41536 0.146595 9.50642C0.535106 11.7105 1.66014 13.535 3.38869 14.9616C5.18125 16.4406 7.24581 17.1657 9.60138 17.0266C11.0319 16.9441 12.6245 16.7526 14.421 15.2321C14.874 15.4576 15.3496 15.5476 16.1381 15.6151C16.7456 15.6716 17.3306 15.5851 17.7836 15.4911C18.4931 15.3411 18.4441 14.6841 18.1876 14.5636C16.1081 13.595 16.5646 13.9891 16.1496 13.67C17.2061 12.42 18.8202 10.1979 19.3182 7.17235C19.3672 6.83834 19.4297 6.36783 19.4222 6.09732C19.4182 5.93231 19.4562 5.86831 19.6447 5.84931C20.1657 5.78931 20.6712 5.64681 21.1357 5.3913C22.4833 4.65528 23.0268 3.44624 23.1548 1.9972C23.1738 1.77569 23.1508 1.54668 22.9168 1.43018ZM11.1749 14.4736C9.15936 12.889 8.18184 12.3675 7.77832 12.39C7.40081 12.4125 7.46881 12.8445 7.55182 13.126C7.63882 13.404 7.75182 13.5955 7.91033 13.8396C8.01983 14.0011 8.09533 14.2411 7.80083 14.4216C7.15181 14.8231 6.02327 14.2866 5.97027 14.2601C4.65673 13.4865 3.5587 12.4655 2.78467 11.069C2.03715 9.72493 1.60314 8.28289 1.53164 6.74384C1.51264 6.37233 1.62214 6.24082 1.99215 6.17332C2.47916 6.08332 2.98118 6.06432 3.46769 6.13582C5.52476 6.43633 7.27581 7.35586 8.74385 8.8129C9.58188 9.64243 10.2159 10.634 10.8689 11.6025C11.5634 12.631 12.3105 13.611 13.262 14.4146C13.598 14.6961 13.866 14.9101 14.1225 15.0681C13.349 15.1546 12.058 15.1731 11.1749 14.4746L11.1749 14.4736ZM12.141 8.25988C12.141 8.09488 12.273 7.96338 12.439 7.96338C12.4765 7.96338 12.5105 7.97088 12.541 7.98188C12.5825 7.99688 12.6205 8.01938 12.6505 8.05338C12.7035 8.10588 12.7335 8.18088 12.7335 8.25988C12.7335 8.42489 12.6015 8.55639 12.4355 8.55639C12.2695 8.55639 12.141 8.42489 12.141 8.25988ZM15.1415 9.79893C14.949 9.87793 14.7565 9.94544 14.5715 9.95294C14.2845 9.96794 13.9715 9.85143 13.8015 9.70893C13.5375 9.48742 13.3485 9.36342 13.2695 8.97691C13.2355 8.8119 13.2545 8.55639 13.2845 8.40989C13.3525 8.09438 13.277 7.89187 13.0545 7.70787C12.8735 7.55786 12.643 7.51636 12.39 7.51636C12.2955 7.51636 12.209 7.47486 12.1445 7.44136C12.039 7.38886 11.9519 7.25735 12.035 7.09585C12.0615 7.04335 12.19 6.91584 12.22 6.89334C12.5635 6.69784 12.9595 6.76184 13.326 6.90834C13.6655 7.04735 13.9225 7.30236 14.292 7.66287C14.6695 8.09838 14.7375 8.21838 14.9525 8.54539C15.1225 8.8009 15.277 9.06341 15.3831 9.36392C15.4471 9.55142 15.3641 9.70493 15.1415 9.79893Z";

const FISH_BOX = { x: -0.25, y: -0.05, w: 23.45, h: 17.27 };

const fishSvg = (cls) =>
  `<svg class="${cls}" viewBox="${FISH_BOX.x} ${FISH_BOX.y} ${FISH_BOX.w} ${FISH_BOX.h}" aria-hidden="true"><path d="${FISH_PATH}"/></svg>`;

const ICON_ALIASES = {
  compose: "square.and.pencil",
  puzzle: "puzzlepiece.extension",
  clock: "clock.arrow.circlepath",
  search: "magnifyingglass",
  stack: "rectangle.stack",
  trace: "point.3.connected.trianglepath.dotted",
  chevron: "chevron.right",
  chevronRight: "chevron.right",
  chevronDown: "chevron.down",
  copy: "doc.on.doc",
  refresh: "arrow.clockwise",
  doc: "doc.text",
  branch: "arrow.right",
  arrowUp: "arrow.up.forward.app",
  check: "checkmark",
  warn: "exclamationmark.shield",
  x: "xmark",
  plus: "plus",
  trash: "trash",
  key: "gearshape",
  stop: "xmark",
  folder: "folder",
  gearshape: "gearshape",
  terminal: "terminal",
  users: "plus",
  history: "clock"
};

function hydrateIcons(root = document) {
  for (const el of $$("[data-icon]", root)) {
    if (el.firstChild) continue;
    el.innerHTML = icon(el.dataset.icon, +(el.dataset.iconSize || 16));
  }
}

function icon(name, size = 16) {
  const sf = ICON_ALIASES[name] || name;
  return `<span class="sf" aria-hidden="true" style="--sf:url(/icons/${sf}.svg);width:${size}px;height:${size}px"></span>`;
}

const state = {
  boot: null,
  sessionId: null,
  session: null,
  running: false,
  sending: false,
  es: null,
  stream: new Map(),
  renderTimers: new Map(),
  drafts: new Map(),
  attachments: [],
  pendingAttachments: 0,
  inspector: null,
  settingsSection: "general",
  approvals: new Map()
};

const INSPECTOR_TABS = [
  { name: "Preview", icon: "eye", help: "preview the latest changed file" },
  { name: "Review", icon: "stack", help: "review file diffs" },
  { name: "Terminal", icon: "terminal", help: "shell commands the agent ran" },
  { name: "Trace", icon: "trace", help: "the run's trajectory" }
];

async function api(path, opts = {}) {
  const res = await fetch(path, {
    method: opts.method || "GET",
    headers: opts.body ? { "Content-Type": "application/json" } : undefined,
    body: opts.body ? JSON.stringify(opts.body) : undefined
  });
  const text = await res.text();
  let data = null;
  try {
    data = text ? JSON.parse(text) : null;
  } catch {
    data = { raw: text };
  }
  if (!res.ok)
    throw Object.assign(new Error(data?.error || res.statusText), { status: res.status, data });
  return data;
}

function esc(s) {
  return String(s ?? "").replace(
    /[&<>"']/g,
    (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]
  );
}

function toast(msg) {
  const t = $("#toast");
  t.textContent = msg;
  t.classList.remove("hidden");
  clearTimeout(t._h);
  t._h = setTimeout(() => t.classList.add("hidden"), 2600);
}

function applyAppearance(mode) {
  const dark =
    mode === "Dark" || (mode === "System" && matchMedia("(prefers-color-scheme: dark)").matches);
  document.documentElement.dataset.theme = dark ? "dark" : "light";
}

async function loadModels() {
  let m = await api("/api/models");
  for (let i = 0; i < 40 && m.state === "loading"; i++) {
    await new Promise((r) => setTimeout(r, 500));
    m = await api("/api/models");
  }
  Object.assign(state.boot, { modelState: m.state, modelError: m.error, models: m.models });
}

async function refreshModels() {
  await api("/api/models/refresh", { method: "POST" });
  await loadModels();
}

async function boot() {
  state.boot = await api("/api/bootstrap");
  applyAppearance(state.boot.settings.appearance);
  applyWidths();
  updateMetrics();
  hydrateIcons();
  renderBrand();
  renderInspectorTabs();
  renderSidebar();
  renderComposer();
  wireChrome();
  newSession();
  if (state.boot.modelState === "loading") {
    loadModels().then(() => {
      if ($("#model-list")) renderSettings();
      renderAccount();
      updateChips();
    });
  }
}

function renderBrand() {
  const slot = $(".brand-fish");
  if (slot && !slot.firstChild) slot.innerHTML = fishSvg("");
}

function updateMetrics() {
  const chat = $("#chat");
  if (!chat) return;
  const pad = 48;
  const avail = Math.max(240, chat.clientWidth - pad);
  const preferred = Math.min(920, Math.max(680, chat.clientWidth * 0.64));
  const col = Math.min(preferred, avail);
  document.documentElement.style.setProperty("--content-w", `${Math.round(col)}px`);
  document.documentElement.style.setProperty("--card-w", `${Math.round(col + 32)}px`);
}

function applyWidths() {
  const s = state.boot.settings;
  if (s.sidebarWidth) document.documentElement.style.setProperty("--side-w", s.sidebarWidth + "px");
  if (s.inspectorWidth)
    document.documentElement.style.setProperty("--ins-w", s.inspectorWidth + "px");
}

function timeAgo(iso) {
  const s = Math.max(0, (Date.now() - new Date(iso).getTime()) / 1000);
  if (s < 60) return "now";
  if (s < 3600) return `${Math.floor(s / 60)}m`;
  if (s < 86400) return `${Math.floor(s / 3600)}h`;
  if (s < 86400 * 7) return `${Math.floor(s / 86400)}d`;
  return new Date(iso).toLocaleDateString(undefined, { month: "short", day: "numeric" });
}

function renderSidebar() {
  const host = $("#session-list");
  const filter = ($("#session-search")?.value || "").trim().toLowerCase();
  const all = state.boot.sessions;
  const sessions = filter ? all.filter((s) => s.title.toLowerCase().includes(filter)) : all;
  host.innerHTML = "";
  if (!sessions.length) {
    const empty = document.createElement("div");
    empty.className = "session-empty";
    empty.textContent = filter ? "Nothing matches" : "No sessions yet";
    host.appendChild(empty);
    renderAccount();
    return;
  }
  for (const s of sessions.slice(0, 100)) {
    const selected = s.id === state.sessionId;
    const row = document.createElement("button");
    row.className = "session-row" + (selected ? " selected" : "") + (s.running ? " running" : "");
    row.title = s.title;
    row.dataset.id = s.id;
    row.innerHTML =
      `<span class="s-title">${esc(s.title)}</span>` +
      `<span class="s-time">${s.running ? "Running" : esc(timeAgo(s.updated))}</span>` +
      `<span class="s-del" role="button" aria-label="Delete session"
                   title="Delete session">${icon("trash", 14)}</span>`;
    row.onclick = (ev) => {
      if (ev.target.closest(".s-del")) {
        ev.stopPropagation();
        confirmDeleteSession(s.id);
        return;
      }
      selectSession(s.id);
    };
    row.oncontextmenu = (ev) => {
      ev.preventDefault();
      contextMenu(ev, [
        { label: "Delete Session", danger: true, run: () => confirmDeleteSession(s.id) }
      ]);
    };
    host.appendChild(row);
  }
  renderAccount();
}

function renderAccount() {
  const s = state.boot.settings;
  const connected = !!s.apiKey && state.boot.modelState === "ready";
  const provider = (s.providers || []).find((p) => p.id === s.provider)?.name || "DeepSeek";
  const named = s.provider === "custom";
  const label = connected
    ? named
      ? "API connected"
      : `${provider} API`
    : named
      ? "Connect API"
      : `Connect ${provider}`;
  const btn = $("#btn-account");
  btn.innerHTML =
    `<span class="foot-icon">${icon(connected ? "check" : "key", 15)}</span>` +
    `<span>${esc(label)}</span>`;
  btn.title = label;
  btn.classList.toggle("accent", !connected);
}

function blankSession() {
  const s = state.boot.settings;
  const now = new Date().toISOString();
  return {
    id: crypto.randomUUID().toUpperCase(),
    title: "New session",
    workspace: s.workspace,
    model: s.model,
    created: now,
    updated: now,
    messages: [],
    changes: [],
    turn: 0,
    draft: true
  };
}

async function newSession() {
  if (state.session && state.session.messages.length === 0 && state.session.draft) {
    focusEditor();
    return;
  }
  stashDraft();
  state.boot.sessions = state.boot.sessions.filter((s) => !(s.draft && s.messages.length === 0));
  const blank = blankSession();
  state.boot.sessions.unshift(blank);
  selectSession(blank.id, true);
}

async function selectSession(id, isNewDraft = false) {
  if (state.sessionId) stashDraft();
  if (state.es) {
    state.es.close();
    state.es = null;
  }
  state.sessionId = id;
  state.running = false;
  state.sending = false;
  state.stream.clear();
  const strip = $("#approval-strip");
  strip.classList.add("hidden");
  strip.innerHTML = "";
  state.approvals.clear();

  const cached = state.boot.sessions.find((s) => s.id === id);
  if (cached?.draft) {
    state.session = cached;
  } else {
    try {
      state.session = await api(`/api/sessions/${id}`);
    } catch {
      state.session = cached || blankSession();
    }
  }
  renderSidebar();
  renderBreadcrumbs();
  renderTranscript();
  restoreDraft();
  syncComposerRun();
  openEvents(id);
  if (state.inspector !== null) refreshInspector();
  if (isNewDraft) focusEditor();
}

async function deleteSession(id) {
  if (id === state.sessionId && state.running) {
    toast("This conversation is still running. Stop it first, then delete it.");
    return;
  }
  await api(`/api/sessions/${id}`, { method: "DELETE" });
  state.boot.sessions = state.boot.sessions.filter((s) => s.id !== id);
  state.drafts.delete(id);
  if (state.sessionId === id) {
    const next = state.boot.sessions[0];
    if (next) selectSession(next.id);
    else newSession();
  } else {
    renderSidebar();
  }
}

function confirmDeleteSession(id) {
  confirmDialog(
    "Delete this conversation?",
    "This removes the saved conversation, not any workspace files.",
    "Delete",
    () => deleteSession(id)
  );
}

function renderBreadcrumbs() {
  const s = state.session;
  if (!s) return;
  const base = (s.workspace || "").replace(/\/+$/, "").split("/").pop() || s.workspace;
  $("#crumb-workspace-text").textContent = base;
  $("#crumb-workspace").title = s.workspace;
  $("#crumb-title").textContent = s.title;
  $("#crumb-title").title = s.title;
}

function openEvents(id) {
  const es = new EventSource(`/api/sessions/${id}/events`);
  state.es = es;
  es.onmessage = (m) => {
    let evt;
    try {
      evt = JSON.parse(m.data);
    } catch {
      return;
    }
    if (state.sessionId !== id) return;
    handleEvent(evt);
  };
}

function handleEvent(evt) {
  switch (evt.type) {
    case "snapshot":
      state.session = evt.session;
      state.running = !!evt.session.running;
      renderBreadcrumbs();
      renderTranscript();
      syncComposerRun();
      if (state.inspector === 1) refreshReview();
      break;
    case "user":
      mergeMessage(evt.message);
      renderTranscript();
      break;
    case "assistant-start":
      mergeMessage({
        id: evt.id,
        role: "assistant",
        content: "",
        reasoning: "",
        steps: [],
        turn: state.session?.turn ?? 0,
        time: new Date().toISOString()
      });
      state.stream.set(evt.id, { text: "", reasoning: "" });
      appendMessage(evt.id, true);
      break;
    case "text": {
      const st = state.stream.get(evt.id) || { text: "", reasoning: "" };
      st.text += evt.delta;
      state.stream.set(evt.id, st);
      const m = findMessage(evt.id);
      if (m) m.content = st.text;
      hideLoader(evt.id);
      scheduleBody(evt.id);
      scrollToBottom();
      break;
    }
    case "reasoning": {
      const st = state.stream.get(evt.id) || { text: "", reasoning: "" };
      st.reasoning += evt.delta;
      state.stream.set(evt.id, st);
      const m = findMessage(evt.id);
      if (m) m.reasoning = st.reasoning;
      scheduleReasoning(evt.id);
      break;
    }
    case "discard":
      if (state.session)
        state.session.messages = state.session.messages.filter((m) => m.id !== evt.id);
      state.stream.delete(evt.id);
      document.querySelector(`[data-msg="${evt.id}"]`)?.remove();
      break;
    case "step-start":
    case "step-finish": {
      const m = findMessage(evt.id);
      if (!m) break;
      const i = m.steps.findIndex((x) => x.id === evt.step.id);
      if (i >= 0) m.steps[i] = evt.step;
      else m.steps.push(evt.step);
      renderSteps(evt.id);
      if (evt.type === "step-finish" && (evt.step.name === "write" || evt.step.name === "edit")) {
        updateReviewBadge();
        if (state.inspector === 1) refreshReview();
      }
      scrollToBottom();
      break;
    }
    case "status":
      setStatus(evt.message, false);
      break;
    case "failed":
      setStatus(evt.message, true);
      break;
    case "change":
      if (state.session) state.session.changes.push(evt.change);
      updateReviewBadge();
      if (state.inspector === 1) refreshReview();
      break;
    case "review-badge":
      updateReviewBadge(evt.count);
      break;
    case "approval":
      showApproval(evt);
      break;
    case "run-ended":
      state.running = false;
      state.sending = false;
      syncComposerRun();
      $("#status-pill").classList.add("hidden");
      reloadSession();
      break;
  }
}

async function reloadSession() {
  if (!state.sessionId) return;
  try {
    state.session = await api(`/api/sessions/${state.sessionId}`);
    renderTranscript();
    if (state.inspector !== null) refreshInspector();
  } catch {}
  const b = await api("/api/bootstrap");
  state.boot.sessions = b.sessions;
  state.boot.modelState = b.modelState;
  state.boot.models = b.models;
  renderSidebar();
  updateChips();
}

const findMessage = (id) => state.session?.messages.find((m) => m.id === id);

function mergeMessage(m) {
  if (!state.session) return;
  const i = state.session.messages.findIndex((x) => x.id === m.id);
  if (i >= 0) state.session.messages[i] = m;
  else state.session.messages.push(m);
}

function setStatus(text, isError) {
  const pill = $("#status-pill");
  if (!text) {
    pill.classList.add("hidden");
    pill.classList.remove("error");
    return;
  }
  pill.classList.remove("hidden");
  pill.classList.toggle("error", !!isError);
  $("#status-text").textContent = text;
}

function placeComposer(inHero) {
  const card = $("#composer-card");
  if (!card) return;
  const target = inHero ? $("#hero-composer-slot") : $("#dock-slot");
  if (target && card.parentElement !== target) target.appendChild(card);
}

function renderTranscript() {
  const t = $("#transcript");
  const s = state.session;
  t.innerHTML = "";
  if (!s || s.messages.length === 0) {
    t.classList.add("hidden");
    renderHero();
    $("#hero").classList.remove("hidden");
    $("#composer-wrap").classList.remove("docked");
    placeComposer(true);
    $(".composer")?.classList.add("hero-mode");
    resizeEditor();
    return;
  }
  $("#hero").classList.add("hidden");
  t.classList.remove("hidden");
  $("#composer-wrap").classList.add("docked");
  placeComposer(false);
  $(".composer")?.classList.remove("hero-mode");
  resizeEditor();

  const inner = document.createElement("div");
  inner.className = "transcript-inner";
  for (const m of s.messages) inner.appendChild(messageDom(m, false));
  t.appendChild(inner);
  hydrateMarkdown(inner);
  refreshTurnActions();
  requestAnimationFrame(scrollToBottom);
}

function renderHero() {
  const hero = $("#hero");
  const card = $("#composer-card");
  if (card) $("#composer-parking").appendChild(card);
  const s = state.session;
  const ws = s?.workspace || state.boot.settings.workspace;
  const base = ws.replace(/\/+$/, "").split("/").pop();
  hero.innerHTML = `
      <div class="hero-stack">
        <div class="hero-headline">
          <span class="hero-fish">${fishSvg("")}</span>
          <span class="hero-title-row">
            <h1 class="hero-title">Into the Unknown</h1>
          </span>
        </div>
        <p class="hero-sub">Ask to read, write, and run code in this workspace.</p>
        <button class="hero-ws" title="${esc(ws)}">
          ${icon("folder", 16)}<span>${esc(base)}</span><span class="chev">${icon("chevronDown", 12)}</span>
        </button>
        <div id="hero-composer-slot" class="hero-composer-slot"></div>
        <div class="hero-examples">
          <button class="btn btn-filled" data-fill="Explain this project and how it is structured.">Explain this project</button>
          <button class="btn btn-filled" data-fill="Review my uncommitted changes.">Review my changes</button>
          <button class="btn btn-filled" data-fill="@">Attach a file</button>
        </div>
      </div>`;
  $(".hero-ws", hero).onclick = chooseWorkspace;
  $$(".hero-examples .btn", hero).forEach((b) => {
    b.onclick = () => {
      setDraftIfEmpty(b.dataset.fill);
      focusEditor();
    };
  });
  placeComposer(true);
  $(".composer")?.classList.add("hero-mode");
  resizeEditor();
}

function messageDom(m, streaming, animate) {
  const el = document.createElement("div");
  el.className = "msg " + (m.role === "user" ? "msg-user" : "msg-assistant");
  if (animate) el.classList.add("enter");
  el.dataset.msg = m.id;

  if (m.role === "user") {
    el.innerHTML = `<div class="user-bubble">${esc(m.content)}</div>`;
    return el;
  }

  el.innerHTML = `
      <div class="msg-head">
        <span class="msg-fish">${fishSvg("")}</span>
        <span class="msg-who">DeepSeek Harness</span>
        <span class="msg-spacer"></span>
        <button class="msg-copy" title="Copy" aria-label="Copy response">${icon("copy", 14)}</button>
      </div>
      <div class="thinking hidden">
        <button class="thinking-head">
          <span class="chev">${icon("chevron", 10)}</span>
          <span>Thinking</span>
        </button>
        <div class="thinking-body hidden"></div>
      </div>
      <div class="steps"></div>
      <div class="turn-loader hidden"><span></span><span></span><span></span></div>
      <div class="msg-body${streaming ? " streaming" : ""}"></div>
      <div class="turn-actions hidden"></div>`;

  el.querySelector(".msg-copy").onclick = () => {
    const text = findMessage(m.id)?.content ?? m.content;
    navigator.clipboard.writeText(text).then(
      () => toast("Copied"),
      () => toast("Couldn't copy")
    );
  };

  const think = el.querySelector(".thinking");
  const thinkBody = el.querySelector(".thinking-body");
  if (m.reasoning) {
    think.classList.remove("hidden");
    thinkBody.textContent = m.reasoning;
  }
  think.querySelector(".thinking-head").onclick = () => {
    const open = !think.classList.contains("open");
    think.classList.toggle("open", open);
    thinkBody.classList.toggle("hidden", !open);
  };

  renderStepsInto(el.querySelector(".steps"), m);
  const body = el.querySelector(".msg-body");
  if (m.content) body.dataset.md = m.content;
  el.querySelector(".turn-loader").classList.toggle("hidden", !(streaming && !m.content));
  return el;
}

function appendMessage(id, streaming) {
  const t = $("#transcript");
  if ($("#hero").classList.contains("hidden") === false) {
    renderTranscript();
    return;
  }
  let inner = t.querySelector(".transcript-inner");
  if (!inner) {
    inner = document.createElement("div");
    inner.className = "transcript-inner";
    t.innerHTML = "";
    t.appendChild(inner);
    t.classList.remove("hidden");
  }
  const m = findMessage(id);
  if (!m) return;
  inner.appendChild(messageDom(m, streaming, true));
  scrollToBottom();
}

function scheduleBody(id) {
  clearTimeout(state.renderTimers.get(id));
  state.renderTimers.set(
    id,
    setTimeout(() => renderBody(id), 45)
  );
}

function renderBody(id) {
  const m = findMessage(id);
  const body = document.querySelector(`[data-msg="${id}"] .msg-body`);
  if (!m || !body) return;
  body.classList.add("streaming");
  if (!m.content) return;
  api("/api/render", { method: "POST", body: { text: m.content } })
    .then((r) => {
      if (!body.isConnected) return;
      body.innerHTML = r.html;
      if (!state.running) body.classList.remove("streaming");
    })
    .catch(() => {});
}

function scheduleReasoning(id) {
  clearTimeout(state.renderTimers.get("r" + id));
  state.renderTimers.set(
    "r" + id,
    setTimeout(() => {
      const m = findMessage(id);
      const el = document.querySelector(`[data-msg="${id}"]`);
      if (!m || !el || !m.reasoning) return;
      const think = el.querySelector(".thinking");
      think.classList.remove("hidden");
      const body = el.querySelector(".thinking-body");
      if (!think.classList.contains("open")) body.textContent = m.reasoning;
    }, 45)
  );
}

function hydrateMarkdown(root) {
  const bodies = $$(".msg-body[data-md]", root);
  if (!bodies.length) return;
  api("/api/render-batch", { method: "POST", body: { texts: bodies.map((b) => b.dataset.md) } })
    .then((r) =>
      bodies.forEach((b, i) => {
        b.innerHTML = r.html[i];
        delete b.dataset.md;
        wireCodeBlocks(b);
      })
    )
    .catch(() => {});
}

function wireCodeBlocks(root) {
  $$(".codeblock", root).forEach((cb) => {
    const btn = $(".codeblock-copy", cb);
    const code = $("pre code", cb);
    if (!btn || !code || btn.dataset.wired) return;
    btn.dataset.wired = "1";
    btn.innerHTML = icon("copy", 12);
    btn.addEventListener("click", async () => {
      try {
        await navigator.clipboard.writeText(code.textContent);
        btn.innerHTML = icon("check", 12);
        setTimeout(() => {
          btn.innerHTML = icon("copy", 12);
        }, 1200);
      } catch {}
    });
  });
}

function stepTitle(step) {
  let p = {};
  try {
    p = JSON.parse(step.payload || "{}");
  } catch {
    p = {};
  }
  const within = (path) => (path ? ` in ${path}` : "");
  const has = (v) => v !== undefined && v !== null && v !== "";
  switch (step.name) {
    case "read": {
      const off = p.offset,
        lim = p.limit;
      let win = "";
      if (has(lim) && lim > 0) win = ` (${off ?? 1} - ${(off ?? 1) + lim - 1})`;
      else if (has(off)) win = ` (from line ${off})`;
      return `Read ${p.file_path ?? ""}${win}`;
    }
    case "write":
      return `Write ${p.file_path ?? ""}`;
    case "edit":
      return `Edit ${p.file_path ?? ""}`;
    case "bash":
      return p.command ?? "bash";
    case "grep": {
      const filter = p.glob ? ` (${p.glob})` : "";
      return `Grep ${p.pattern ?? ""}${within(p.path)}${filter}`;
    }
    case "glob":
      return `Glob ${p.pattern ?? ""}${within(p.path)}`;
    case "web_fetch":
      return p.url ?? "web_fetch";
    case "web_search":
      return p.query ?? "web_search";
    default:
      if (step.name.startsWith("mcp__")) return step.name.slice(5).replace(/__/g, " · ");
      return [step.name, p.description].filter(Boolean).join(": ");
  }
}

function stepDuration(ms) {
  if (!ms || ms < 100) return "";
  if (ms < 1000) return `${ms} ms`;
  return `${(ms / 1000).toFixed(1)}s`;
}

const TOOL_GLYPH = {
  read: "doc",
  write: "pencil",
  edit: "pencil",
  bash: "terminal",
  grep: "search",
  glob: "folder",
  web_fetch: "globe",
  web_search: "globe",
  schedule_create: "clock",
  schedule_list: "clock",
  schedule_delete: "clock",
  subagent: "users",
  plugin_manager: "puzzle"
};

function fmtDur(ms) {
  if (!ms || ms < 100) return "";
  return ms < 1000 ? `${Math.round(ms)} ms` : `${(ms / 1000).toFixed(1)}s`;
}

function renderSteps(id) {
  const el = document.querySelector(`[data-msg="${id}"] .steps`);
  if (el) renderStepsInto(el, findMessage(id));
}

function renderStepsInto(container, m) {
  if (!container || !m) return;
  container.innerHTML = "";
  for (const st of m.steps) {
    let p = {};
    try {
      p = JSON.parse(st.payload || "{}");
    } catch {
      p = {};
    }
    const wrap = document.createElement("div");
    wrap.className = "step";

    const title = stepTitle(st).replace(/\n/g, " ").slice(0, 90);
    const failed = st.status === "error" || st.status === "denied";
    const glyph = failed ? icon("warn", 14) : icon(TOOL_GLYPH[st.name] || "wrench", 14);
    let meta = ["failed", "error", "denied", "ok", "done"].includes(st.status)
      ? stepDuration(st.durationMS)
      : "";
    if (st.status === "denied") meta = "Denied";
    else if (st.status === "error") meta = "Failed";

    const canReview =
      (st.name === "write" || st.name === "edit") && st.status === "ok" && p.file_path;

    wrap.innerHTML = `
          <button class="step-row" type="button" aria-expanded="false"
                  title="${esc(p.description || title)}">
            <span class="step-glyph">${glyph}</span>
            <span class="step-title">${esc(title)}</span>
            <span class="step-meta">${esc(meta)}</span>
            ${canReview ? `<span class="step-review">Review</span>` : ""}
            <span class="step-chev">${icon("chevronRight", 11)}</span>
          </button>`;

    const row = wrap.querySelector(".step-row");
    const input = st.payload || "";
    const output = st.result || "";
    const hasDetail = !!(input || output);

    const buildDetail = () => {
      const card = document.createElement("div");
      card.className = "step-detail";
      const section = (head, body) => {
        const clipped = body.length > 6000 ? body.slice(0, 6000) + "\n… (truncated)" : body;
        return `<div class="step-section"><div class="step-section-head">${head}</div>
                        <div class="step-section-body${st.status === "error" ? " error" : ""}">${esc(clipped)}</div></div>`;
      };
      if (input) card.innerHTML += section("INPUT", input);
      if (output) card.innerHTML += section("OUTPUT", output);
      if (!input && !output) card.innerHTML += section("DETAIL", "(no details)");
      return card;
    };

    let detail = null;
    const setOpen = (open) => {
      row.setAttribute("aria-expanded", String(open));
      wrap.classList.toggle("open", open);
      if (open) {
        if (!detail) {
          detail = buildDetail();
          wrap.appendChild(detail);
        }
        detail.hidden = false;
      } else if (detail) {
        detail.hidden = true;
      }
    };

    row.onclick = (ev) => {
      if (ev.target.closest(".step-review")) return;
      setOpen(row.getAttribute("aria-expanded") !== "true");
    };
    const review = wrap.querySelector(".step-review");
    if (review) {
      review.onclick = (ev) => {
        ev.stopPropagation();
        openPreview(p.file_path);
      };
    }

    if (st.status === "error" && hasDetail) setOpen(true);

    container.appendChild(wrap);
  }
}

function hideLoader(id) {
  document.querySelector(`[data-msg="${id}"] .turn-loader`)?.classList.add("hidden");
}

function refreshTurnActions() {
  for (const el of $$("#transcript .msg-assistant")) {
    const actions = el.querySelector(".turn-actions");
    actions.innerHTML = "";
    actions.classList.add("hidden");
    actions.classList.remove("always");
  }
  if (state.running) return;
  const msgs = state.session?.messages ?? [];
  const tails = [];
  let lastAssistant = null;
  for (const m of msgs) {
    if (m.role === "user") {
      if (lastAssistant) tails.push(lastAssistant);
      lastAssistant = null;
    } else if (m.role === "assistant") {
      lastAssistant = m;
    }
  }
  if (lastAssistant) tails.push(lastAssistant);
  tails.forEach((m, i) => {
    const el = document.querySelector(`[data-msg="${m.id}"]`);
    if (!el) return;
    const actions = el.querySelector(".turn-actions");
    const latest = i === tails.length - 1;
    let html = `<button data-act="branch" title="Branch into a new conversation">${icon("branch", 14)}</button>`;
    if (!latest)
      html += `<button data-act="rewind" title="Rewind to here">${icon("rewind", 14)}</button>`;
    if (latest)
      html += `<button data-act="regen" title="Regenerate response">${icon("refresh", 14)}</button>`;
    actions.innerHTML = html;
    actions.classList.remove("hidden");
    actions.classList.toggle("always", latest);
    $$("button", actions).forEach((b) => {
      b.onclick = () => turnAction(b.dataset.act, m);
    });
  });
}

async function turnAction(act, m) {
  const sid = state.sessionId;
  if (act === "branch") {
    try {
      const copy = await api(`/api/sessions/${sid}/branch`, {
        method: "POST",
        body: { turn: m.turn }
      });
      const b = await api("/api/bootstrap");
      state.boot.sessions = b.sessions;
      renderSidebar();
      selectSession(copy.id);
    } catch (e) {
      toast(e.message);
    }
  } else if (act === "rewind") {
    let plan;
    try {
      plan = await api(`/api/sessions/${sid}/rewind`, {
        method: "POST",
        body: { keepingTurns: m.turn }
      });
    } catch (e) {
      toast(e.message);
      return;
    }
    const p = plan.plan;
    const lines = [
      `The ${plan.laterTurns === 1 ? "later turn is" : `${plan.laterTurns} later turns are`} removed from this conversation.`
    ];
    if (p.restores.length) {
      const names = p.restores
        .map((r) => r.path.split("/").pop())
        .slice(0, 4)
        .join(", ");
      lines.push(
        `Restores ${p.restores.length === 1 ? "1 file" : p.restores.length + " files"} the agent changed: ${names}${p.restores.length > 4 ? ` and ${p.restores.length - 4} more` : ""}.`
      );
    }
    if (p.conflicts.length) {
      const names = p.conflicts
        .map((c) => c.split("/").pop())
        .slice(0, 4)
        .join(", ");
      lines.push(
        `Leaves ${p.conflicts.length} file(s) as they are because they changed since: ${names}.`
      );
    }
    if (p.unrestorable.length)
      lines.push(`Can't restore ${p.unrestorable.length} file(s): the original wasn't text.`);
    lines.push("Commands the agent ran aren't undone.");
    confirmDialog("Rewind to here?", lines.join("\n\n"), "Rewind", async () => {
      try {
        const r = await api(`/api/sessions/${sid}/rewind/apply`, {
          method: "POST",
          body: { keepingTurns: m.turn }
        });
        state.session = r.session;
        state.boot.sessions = state.boot.sessions.map((x) =>
          x.id === r.session.id ? { ...x, title: r.session.title, updated: r.session.updated } : x
        );
        renderSidebar();
        renderBreadcrumbs();
        renderTranscript();
        if (state.inspector !== null) refreshInspector();
        if (r.failures?.length) toast("Couldn't restore " + r.failures.join("; "));
      } catch (e) {
        toast(e.message);
      }
    });
  } else if (act === "regen") {
    confirmDialog(
      "Regenerate the last response?",
      "The last response is replaced with a new one. Files it changed are restored first; commands it ran aren't undone.",
      "Regenerate",
      async () => {
        try {
          await api(`/api/sessions/${sid}/regenerate`, { method: "POST", body: {} });
        } catch (e) {
          toast(e.message);
        }
      }
    );
  }
}

function showApproval(evt) {
  const strip = $("#approval-strip");
  strip.classList.remove("hidden");
  const card = document.createElement("div");
  card.className = "approval-card";
  card.innerHTML = `
      <div class="approval-title">Approval needed: ${esc(evt.name)}</div>
      <div class="approval-summary">${esc(evt.summary)}</div>
      <div class="approval-actions">
        <button class="btn btn-quiet" data-ap="0">Reject</button>
        <button class="btn btn-primary" data-ap="1">Allow</button>
      </div>`;
  $$("button", card).forEach((b) => {
    b.onclick = async () => {
      await api(`/api/approvals/${evt.id}`, {
        method: "POST",
        body: { allow: b.dataset.ap === "1" }
      });
      card.remove();
      state.approvals.delete(evt.id);
      if (!strip.children.length) strip.classList.add("hidden");
    };
  });
  strip.appendChild(card);
  state.approvals.set(evt.id, card);
  scrollToBottom();
}

function renderComposer() {
  const wrap = $("#composer-wrap");
  wrap.innerHTML = `
      <div class="composer">
        <div id="dictate-popup" class="dictate-popup hidden" role="status" aria-live="polite">
          <div class="dictate-head">
            <div class="dictate-status">
              <span class="dictate-dot"></span>
              <span id="dictate-label" class="dictate-label">Listening</span>
              <span id="dictate-timer" class="dictate-timer">00:00</span>
            </div>
            <div class="dictate-actions">
              <button type="button" id="dictate-cancel" class="dictate-btn dictate-btn-cancel" title="Discard recording">Cancel</button>
              <button type="button" id="dictate-done" class="dictate-btn dictate-btn-done" title="Stop and insert">Done</button>
            </div>
          </div>
          <div class="dictate-wave-wrap">
            <canvas id="dictate-wave" class="dictate-wave" width="440" height="36"></canvas>
          </div>
        </div>
        <div class="attach-strip hidden"></div>
        <div class="composer-editor">
          <textarea id="editor" rows="1" aria-label="Message" spellcheck="true"></textarea>
          <div class="composer-placeholder">Describe what you want to build.  / commands, @ files</div>
        </div>
        <div class="composer-toolbar">
          <div class="toolbar-left">
            <button class="add-btn" id="btn-attach" title="Add files or run commands"
                    aria-label="Add files or run commands">${icon("plus", 15)}</button>
            <button class="chip" id="chip-autonomy" title="Tool permissions"></button>
            <button class="add-btn" id="btn-dictate" title="Dictate (⌥D)"
                    aria-label="Dictate" aria-pressed="false">${icon("mic", 15)}</button>
          </div>
          <div class="toolbar-right">
            <button class="chip" id="chip-profile" title="Agent profile"></button>
            <button class="chip" id="chip-model" title="Model"></button>
            <button class="send-btn" id="btn-send" title="Send (Return)" aria-label="Send message">${icon("arrowUp", 14)}</button>
          </div>
        </div>
      </div>`;

  const editor = $("#editor");
  editor.addEventListener("input", updateEditor);
  editor.addEventListener("keydown", (ev) => {
    const submit = ev.key === "Enter" && !ev.shiftKey && !ev.isComposing;
    if (submit) {
      ev.preventDefault();
      submitMessage();
    }
  });
  editor.addEventListener("focus", () => $(".composer").classList.add("focused"));
  editor.addEventListener("blur", () => $(".composer").classList.remove("focused"));
  $("#btn-send").onclick = () => {
    state.running ? cancelRun() : submitMessage();
  };
  $("#btn-attach").onclick = attachFiles;
  $("#btn-dictate").onclick = toggleDictation;
  $("#dictate-cancel").onclick = cancelDictation;
  $("#dictate-done").onclick = stopDictation;
  $("#chip-model").onclick = (ev) => modelMenu(ev.currentTarget);
  $("#chip-profile").onclick = (ev) => profileMenu(ev.currentTarget);
  $("#chip-autonomy").onclick = (ev) => autonomyMenu(ev.currentTarget);
  updateChips();
  updateEditor();
}

const focusEditor = () => $("#editor")?.focus();

function updateEditor() {
  const editor = $("#editor");
  if (!editor) return;
  $(".composer-placeholder").classList.toggle("hidden", editor.value.length > 0);
  const canSend =
    state.running ||
    (state.pendingAttachments === 0 &&
      (editor.value.trim().length > 0 || state.attachments.length > 0));
  $("#btn-send").disabled = !canSend;
  resizeEditor();
}

function resizeEditor() {
  const editor = $("#editor");
  if (!editor) return;
  const min = $(".composer")?.classList.contains("hero-mode") ? 44 : 36;
  editor.style.height = "auto";
  editor.style.height = Math.min(336, Math.max(min, editor.scrollHeight)) + "px";
}

function updateChips() {
  const model = $("#chip-model");
  if (!model) return;
  const models = state.boot.models || [];
  if (state.boot.modelState !== "ready" || !models.length) {
    model.disabled = true;
    model.innerHTML = `<span class="chip-text">Connect to load models</span>`;
  } else {
    model.disabled = false;
    model.innerHTML = `<span class="chip-text">${esc(currentModel())}</span><span class="chev">${icon("chevronDown", 11)}</span>`;
  }
  $("#chip-profile").innerHTML =
    `<span class="chip-text">${esc(state.boot.settings.agentProfile)}</span><span class="chev">${icon("chevronDown", 11)}</span>`;
  const labels = {
    Ask: "Ask for everything",
    AutoRead: "Auto-approve reads",
    AutoWrite: "Auto read+write",
    Full: "Full access"
  };
  $("#chip-autonomy").innerHTML =
    `<span class="chip-text">${esc(labels[state.boot.settings.autonomy] || labels.Ask)}</span><span class="chev">${icon("chevronDown", 11)}</span>`;
}

function currentModel() {
  const models = state.boot.models || [];
  const s = state.session;
  if (s && models.includes(s.model)) return s.model;
  if (models.includes(state.boot.settings.model)) return state.boot.settings.model;
  return models[0] || state.boot.settings.model || "";
}

function modelMenu(anchor) {
  const models = state.boot.models || [];
  if (!models.length) return;
  const current = currentModel();
  menu(
    anchor,
    models.map((m) => ({ label: m, checked: m === current })),
    async (m) => {
      if (state.session) state.session.model = m;
      updateChips();
    }
  );
}

function profileMenu(anchor) {
  menu(
    anchor,
    state.boot.profiles.map((p) => ({
      label: p.id,
      checked: p.id === state.boot.settings.agentProfile
    })),
    async (id) => {
      await api("/api/settings", { method: "POST", body: { agentProfile: id } });
      state.boot.settings.agentProfile = id;
      updateChips();
    }
  );
}

function autonomyMenu(anchor) {
  const rows = [
    { value: "Ask", label: "Ask for everything" },
    { value: "AutoRead", label: "Auto-approve reads" },
    { value: "AutoWrite", label: "Auto-approve reads + writes" },
    { value: "Full", label: "Full autonomy" }
  ].map((r) => ({
    label: r.label,
    value: r.value,
    checked: r.value === state.boot.settings.autonomy
  }));
  menu(anchor, rows, async (_label, row) => {
    await api("/api/settings", { method: "POST", body: { autonomy: row.value } });
    state.boot.settings.autonomy = row.value;
    updateChips();
  });
}

function menu(anchor, rows, onPick) {
  if (openMenuAnchor === anchor) {
    closeMenu();
    return;
  }
  closeMenu();
  openMenuAnchor = anchor;
  const m = document.createElement("div");
  m.className = "popup-menu";
  const r = anchor.getBoundingClientRect();
  m.style.left = Math.round(Math.min(r.left, innerWidth - 260)) + "px";
  m.style.top = Math.round(r.bottom + 4) + "px";
  for (const row of rows) {
    const b = document.createElement("button");
    b.className = "popup-item" + (row.checked ? " checked" : "");
    b.innerHTML =
      `<span class="popup-check">${row.checked ? icon("check", 12) : ""}</span>` +
      `<span class="popup-label">${esc(row.label)}</span>`;
    b.onclick = () => {
      closeMenu();
      onPick(row.label, row);
    };
    m.appendChild(b);
  }
  m.dataset.anchor = anchor.id || "";
  popup(m);
}

let openMenuAnchor = null;

function contextMenu(ev, rows) {
  closeMenu();
  const m = document.createElement("div");
  m.className = "popup-menu";
  m.style.left = Math.min(ev.clientX, innerWidth - 220) + "px";
  m.style.top = Math.min(ev.clientY, innerHeight - 100) + "px";
  for (const row of rows) {
    const b = document.createElement("button");
    b.className = "popup-item" + (row.danger ? " danger" : "");
    b.innerHTML = `<span class="popup-check"></span><span class="popup-label">${esc(row.label)}</span>`;
    b.onclick = () => {
      closeMenu();
      row.run();
    };
    m.appendChild(b);
  }
  popup(m);
}

function popup(m) {
  document.body.appendChild(m);
  setTimeout(() => document.addEventListener("pointerdown", outside, { once: true }), 0);
  function outside(ev) {
    const own = openMenuAnchor;
    if (m.contains(ev.target) || (own && own.contains(ev.target))) {
      document.addEventListener("pointerdown", outside, { once: true });
    } else {
      closeMenu();
    }
  }
}

const closeMenu = () => {
  $$(".popup-menu").forEach((m) => m.remove());
  openMenuAnchor = null;
};

function renderAttachStrip() {
  const strip = $(".attach-strip");
  if (!strip) return;
  strip.innerHTML = "";
  strip.classList.toggle(
    "hidden",
    state.attachments.length === 0 && state.pendingAttachments === 0
  );
  if (state.pendingAttachments > 0) {
    const reading = document.createElement("span");
    reading.className = "att-reading";
    reading.textContent = `Reading ${state.pendingAttachments} file${state.pendingAttachments === 1 ? "" : "s"}…`;
    strip.appendChild(reading);
  }
  state.attachments.forEach((a, i) => {
    const chip = document.createElement("span");
    chip.className = "att-chip";
    chip.innerHTML = `<span class="att-icon">${icon("doc", 12)}</span>
            <span class="att-name" title="${esc(a.path)}">${esc(a.name)}</span>
            <button title="Remove attachment" aria-label="Remove attachment">${icon("x", 9)}</button>`;
    chip.querySelector("button").onclick = () => {
      state.attachments.splice(i, 1);
      renderAttachStrip();
      updateEditor();
    };
    strip.appendChild(chip);
  });
}

const dictation = {
  recorder: null,
  chunks: [],
  active: false,
  busy: false,
  startedAt: 0,
  analyser: null,
  rafId: 0,
  levels: new Array(48).fill(0.08),
  liveTimer: 0,
  liveInFlight: false,
  liveAbort: null,
  lastLiveCount: 0,
  liveText: "",
  anchorStart: 0,
  anchorEnd: 0,
  insertedLen: 0
};

async function fetchDictationState() {
  try {
    return await api("/api/dictation");
  } catch {
    return { ready: false, state: "Unknown", error: null, models: [] };
  }
}

async function ensureDictationModel() {
  const st = await fetchDictationState();
  if (st.ready) return true;
  if (st.state === "Downloading") return waitForModel();
  const rec = (st.models || []).find((m) => m.id === st.model);
  const size = rec ? ` (${rec.mb}\u2009MB)` : "";
  const ok = await confirmAsync(
    "Enable dictation?",
    `Dictation runs a Whisper model locally${size}. It downloads once and ` +
      "then works offline; recordings are never uploaded.",
    "Download"
  );
  if (!ok) return false;
  await api("/api/dictation/model", { method: "POST" });
  toast("Downloading dictation model…");
  return waitForModel();
}

async function waitForModel() {
  for (let i = 0; i < 900; i++) {
    const st = await fetchDictationState();
    if (st.ready) return true;
    if (st.state === "Failed") {
      toast(st.error || "Model download failed");
      return false;
    }
    await new Promise((r) => setTimeout(r, 1000));
  }
  toast("Model download is taking longer than expected");
  return false;
}

async function toggleDictation() {
  if (dictation.busy) return;
  if (dictation.active) {
    stopDictation();
    return;
  }
  await startDictation();
}

async function startDictation() {
  const btn = $("#btn-dictate");
  if (!(await ensureDictationModel())) return;
  let stream;
  try {
    stream = await navigator.mediaDevices.getUserMedia({
      audio: { channelCount: 1, echoCancellation: true, noiseSuppression: true }
    });
  } catch (e) {
    toast("Microphone permission was denied");
    return;
  }
  dictation.stream = stream;
  dictation.chunks = [];
  dictation.active = true;
  dictation.startedAt = Date.now();

  const ctx = new (window.AudioContext || window.webkitAudioContext)();
  const src = ctx.createMediaStreamSource(stream);
  const analyser = ctx.createAnalyser();
  analyser.fftSize = 128;
  analyser.smoothingTimeConstant = 0.72;
  const node = ctx.createScriptProcessor(4096, 1, 1);
  dictation.ctx = ctx;
  dictation.analyser = analyser;
  dictation.node = node;
  dictation.src = src;
  dictation.levels.fill(0.08);
  node.onaudioprocess = (e) => {
    const buf = e.inputBuffer.getChannelData(0);
    dictation.chunks.push(new Float32Array(buf));
  };
  src.connect(analyser);
  src.connect(node);
  node.connect(ctx.destination);

  btn?.classList.add("recording");
  btn?.setAttribute("aria-pressed", "true");
  btn?.setAttribute("title", "Stop dictation");
  dictation.lastLiveCount = 0;
  dictation.liveText = "";
  const editor = $("#editor");
  dictation.anchorStart = editor ? (editor.selectionStart ?? editor.value.length) : 0;
  dictation.anchorEnd = editor ? (editor.selectionEnd ?? dictation.anchorStart) : 0;
  dictation.insertedLen = 0;
  showDictationPopup("recording");
  startDictationWaveform();
  startLiveTranscriptionLoop();
}

function formatDictationTime(ms) {
  const secs = Math.max(0, Math.floor(ms / 1000));
  const m = String(Math.floor(secs / 60)).padStart(2, "0");
  const s = String(secs % 60).padStart(2, "0");
  return `${m}:${s}`;
}

function showDictationPopup(mode) {
  const pop = $("#dictate-popup");
  const label = $("#dictate-label");
  const timer = $("#dictate-timer");
  if (!pop) return;
  pop.classList.remove("hidden", "transcribing");
  if (mode === "transcribing") {
    pop.classList.add("transcribing");
    if (label) label.textContent = "Finalizing…";
  } else {
    if (label) label.textContent = "Listening";
    if (timer) timer.textContent = "00:00";
  }
}

function hideDictationPopup() {
  const pop = $("#dictate-popup");
  if (!pop) return;
  pop.classList.add("hidden");
  pop.classList.remove("transcribing");
}

function startDictationWaveform() {
  cancelAnimationFrame(dictation.rafId);
  const canvas = $("#dictate-wave");
  const timer = $("#dictate-timer");
  if (!canvas) return;
  const freq = dictation.analyser ? new Uint8Array(dictation.analyser.frequencyBinCount) : null;
  let frame = 0;

  const draw = () => {
    if (!dictation.active && !dictation.busy) return;
    const dpr = window.devicePixelRatio || 1;
    const w = canvas.clientWidth || 440;
    const h = canvas.clientHeight || 36;
    if (canvas.width !== Math.round(w * dpr) || canvas.height !== Math.round(h * dpr)) {
      canvas.width = Math.round(w * dpr);
      canvas.height = Math.round(h * dpr);
    }
    const g = canvas.getContext("2d");
    g.setTransform(dpr, 0, 0, dpr, 0, 0);
    g.clearRect(0, 0, w, h);

    const cs = getComputedStyle(document.documentElement);
    const primary = dictation.busy
      ? cs.getPropertyValue("--accent").trim() || "#2563EB"
      : cs.getPropertyValue("--error-primary").trim() || "#BA2723";
    const secondary = dictation.busy ? "#60A5FA" : "#F59E0B";

    if (dictation.active && timer) {
      timer.textContent = formatDictationTime(Date.now() - dictation.startedAt);
    }

    const bars = dictation.levels.length;
    if (dictation.active && dictation.analyser && freq) {
      dictation.analyser.getByteFrequencyData(freq);
      let sum = 0;
      const span = Math.max(1, Math.floor(freq.length * 0.55));
      for (let i = 0; i < span; i++) sum += freq[i];
      const rms = Math.min(1, (sum / (span * 255)) * 2.6);
      if (frame % 2 === 0) {
        dictation.levels.shift();
        dictation.levels.push(Math.max(0.07, rms));
      }
    } else if (dictation.busy) {
      for (let i = 0; i < bars; i++) {
        dictation.levels[i] = 0.14 + 0.28 * (0.5 + 0.5 * Math.sin(frame * 0.16 - i * 0.3));
      }
    }

    const grad = g.createLinearGradient(0, 0, 0, h);
    grad.addColorStop(0, secondary);
    grad.addColorStop(0.5, primary);
    grad.addColorStop(1, secondary);

    const gap = 3;
    const barW = Math.max(2.5, (w - gap * (bars - 1)) / bars);
    for (let i = 0; i < bars; i++) {
      const amp = dictation.levels[i];
      const barH = Math.max(4, Math.round(amp * (h - 4)));
      const x = i * (barW + gap);
      const y = (h - barH) / 2;
      const r = Math.min(barW / 2, barH / 2);
      const edgeFade = Math.min(1, (i + 1) / 4, (bars - i) / 4);
      g.globalAlpha = 0.35 + 0.65 * edgeFade;
      g.fillStyle = grad;
      g.beginPath();
      g.roundRect(x, y, barW, barH, r);
      g.fill();
    }
    g.globalAlpha = 1;
    frame++;
    dictation.rafId = requestAnimationFrame(draw);
  };
  dictation.rafId = requestAnimationFrame(draw);
}

async function prepareWavFromChunks(blocks, sampleRate) {
  const total = blocks.reduce((n, b) => n + b.length, 0);
  if (total < sampleRate * 0.25) return null;
  const merged = new Float32Array(total);
  let o = 0;
  for (const b of blocks) {
    merged.set(b, o);
    o += b.length;
  }

  const target = 16000;
  const off = new OfflineAudioContext(1, Math.ceil((total * target) / sampleRate), target);
  const buf = off.createBuffer(1, total, sampleRate);
  buf.copyToChannel(merged, 0);
  const s = off.createBufferSource();
  s.buffer = buf;
  s.connect(off.destination);
  s.start();
  const rendered = await off.startRendering();
  const pcm = rendered.getChannelData(0);

  let peak = 0,
    loud = 0;
  for (let i = 0; i < pcm.length; i++) {
    const a = Math.abs(pcm[i]);
    if (a > peak) peak = a;
    if (a > 0.015) loud++;
  }
  if (peak < 0.015 || loud / pcm.length < 0.005) return null;
  return encodeWav16(pcm, target);
}

function startLiveTranscriptionLoop() {
  clearInterval(dictation.liveTimer);
  dictation.liveTimer = setInterval(async () => {
    if (!dictation.active || dictation.liveInFlight) return;
    const count = dictation.chunks.length;
    if (count <= dictation.lastLiveCount) return;

    const sampleRate = dictation.ctx?.sampleRate || 48000;
    const snapshot = dictation.chunks.slice();
    dictation.liveInFlight = true;
    const ac = new AbortController();
    dictation.liveAbort = ac;
    try {
      const wav = await prepareWavFromChunks(snapshot, sampleRate);
      if (!wav || !dictation.active) return;
      const fd = new FormData();
      fd.append("audio", new Blob([wav], { type: "audio/wav" }), "live.wav");
      const r = await fetch("/api/dictation/transcribe", {
        method: "POST",
        body: fd,
        signal: ac.signal
      });
      const d = await r.json();
      if (!dictation.active) return;
      dictation.lastLiveCount = count;
      if (d.text) {
        dictation.liveText = d.text;
        applyDictatedSpan(d.text);
      }
    } catch {
    } finally {
      dictation.liveInFlight = false;
      if (dictation.liveAbort === ac) dictation.liveAbort = null;
    }
  }, 1500);
}

function teardownDictationAudio() {
  dictation.active = false;
  clearInterval(dictation.liveTimer);
  try {
    dictation.liveAbort?.abort();
  } catch {}
  dictation.liveAbort = null;
  cancelAnimationFrame(dictation.rafId);
  dictation.analyser = null;
  try {
    dictation.node?.disconnect();
  } catch {}
  try {
    dictation.src?.disconnect();
  } catch {}
  dictation.stream?.getTracks().forEach((t) => t.stop());
  const sampleRate = dictation.ctx?.sampleRate || 48000;
  dictation.ctx?.close().catch(() => {});
  const btn = $("#btn-dictate");
  btn?.classList.remove("recording");
  btn?.setAttribute("aria-pressed", "false");
  btn?.setAttribute("title", "Dictate (⌥D)");
  return sampleRate;
}

function cancelDictation() {
  if (!dictation.active) return;
  teardownDictationAudio();
  dictation.chunks = [];
  if (dictation.insertedLen > 0) {
    const editor = $("#editor");
    if (editor) {
      const s = dictation.anchorStart;
      editor.value = editor.value.slice(0, s) + editor.value.slice(s + dictation.insertedLen);
      editor.setSelectionRange(s, s);
      editor.dispatchEvent(new Event("input", { bubbles: true }));
    }
    dictation.insertedLen = 0;
  }
  hideDictationPopup();
}

function stopDictation() {
  const sampleRate = teardownDictationAudio();
  finishDictation(sampleRate);
}

async function finishDictation(sampleRate) {
  const blocks = dictation.chunks;
  dictation.chunks = [];
  if (!blocks.length) {
    hideDictationPopup();
    return;
  }

  dictation.busy = true;
  showDictationPopup("transcribing");
  startDictationWaveform();
  const btn = $("#btn-dictate");
  btn?.classList.add("busy");
  try {
    const wav = await prepareWavFromChunks(blocks, sampleRate);
    if (!wav) {
      if (dictation.liveText) applyDictatedSpan(dictation.liveText, true);
      return;
    }
    const fd = new FormData();
    fd.append("audio", new Blob([wav], { type: "audio/wav" }), "dictation.wav");
    const r = await fetch("/api/dictation/transcribe", { method: "POST", body: fd });
    const d = await r.json();
    if (d.error) {
      toast(d.error);
      return;
    }
    applyDictatedSpan(d.text || dictation.liveText || "", true);
  } catch (e) {
    toast(e.message);
  } finally {
    dictation.busy = false;
    cancelAnimationFrame(dictation.rafId);
    hideDictationPopup();
    btn?.classList.remove("busy");
  }
}

function encodeWav16(samples, sampleRate) {
  const buf = new ArrayBuffer(44 + samples.length * 2);
  const v = new DataView(buf);
  const str = (o, s) => {
    for (let i = 0; i < s.length; i++) v.setUint8(o + i, s.charCodeAt(i));
  };
  str(0, "RIFF");
  v.setUint32(4, 36 + samples.length * 2, true);
  str(8, "WAVE");
  str(12, "fmt ");
  v.setUint32(16, 16, true);
  v.setUint16(20, 1, true);
  v.setUint16(22, 1, true);
  v.setUint32(24, sampleRate, true);
  v.setUint32(28, sampleRate * 2, true);
  v.setUint16(32, 2, true);
  v.setUint16(34, 16, true);
  str(36, "data");
  v.setUint32(40, samples.length * 2, true);
  let o = 44;
  for (let i = 0; i < samples.length; i++, o += 2) {
    const x = Math.max(-1, Math.min(1, samples[i]));
    v.setInt16(o, x < 0 ? x * 0x8000 : x * 0x7fff, true);
  }
  return buf;
}

function applyDictatedSpan(text, finalize = false) {
  const editor = $("#editor");
  if (!editor || !text) return;
  const start = dictation.anchorStart;
  const end = dictation.insertedLen > 0 ? start + dictation.insertedLen : dictation.anchorEnd;
  const before = editor.value.slice(0, start);
  const after = editor.value.slice(end);
  const lead = start > 0 && !/\s$/.test(before) ? " " : "";
  const tail = after.length > 0 && !/^\s/.test(after) ? " " : "";
  const chunk = lead + text + tail;
  editor.value = before + chunk + after;
  dictation.insertedLen = chunk.length;
  const caret = start + lead.length + text.length;
  editor.setSelectionRange(caret, caret);
  editor.dispatchEvent(new Event("input", { bubbles: true }));
  if (finalize) editor.focus();
}

async function renderDictationSection() {
  const list = $("#dictation-list");
  if (!list) return;
  const st = await fetchDictationState();
  list.innerHTML = `<div class="popup-menu" style="position:static;box-shadow:none;border:0.5px solid var(--border-l2);width:100%">${(
    st.models || []
  )
    .map(
      (m) => `
      <button class="popup-item model-choice${m.id === st.model ? " checked" : ""}" data-dict="${m.id}">
        <span class="popup-check">${m.id === st.model ? icon("check", 12) : ""}</span>
        <span class="popup-label" style="display:flex;flex-direction:column;align-items:flex-start;gap:1px;white-space:normal">
          <span>${esc(m.id)} <span class="set-hint" style="display:inline">
            ${m.mb}&thinsp;MB · ${m.wer}% WER${m.downloaded ? " · downloaded" : ""}</span></span>
          <span class="set-hint">${esc(m.note)}</span>
        </span>
      </button>`
    )
    .join("")}</div>`;
  $$("#dictation-list .model-choice").forEach((b) => {
    b.onclick = async () => {
      b.classList.add("busy");
      await api("/api/dictation/model", { method: "POST", body: { model: b.dataset.dict } });
      const err = await waitForDictation();
      if (err) toast(err);
      renderDictationSection();
    };
  });
  const status = $("#dictation-status");
  if (st.state === "Downloading") status.textContent = `Downloading ${st.model} · ${st.progress}%`;
  else if (st.state === "Failed") status.textContent = st.error || "Model download failed";
  else if (st.ready) status.textContent = `Ready · ${st.model} loaded`;
  else status.textContent = "Not downloaded yet.";
}

async function waitForDictation() {
  for (let i = 0; i < 900; i++) {
    const st = await fetchDictationState();
    const el = $("#dictation-status");
    if (el && st.state === "Downloading")
      el.textContent = `Downloading ${st.model} · ${st.progress}%`;
    if (st.ready) return null;
    if (st.state === "Failed") return st.error || "Download failed";
    await new Promise((r) => setTimeout(r, 1000));
  }
  return "Download is taking longer than expected";
}

async function attachFiles() {
  const path = prompt("Attach a workspace file (relative or absolute path):");
  if (!path) return;
  state.pendingAttachments++;
  renderAttachStrip();
  updateEditor();
  try {
    const r = await api("/api/attachments", {
      method: "POST",
      body: { sessionId: state.sessionId, paths: [path] }
    });
    state.attachments.push(...r.attachments);
  } catch (e) {
    toast(e.message);
  } finally {
    state.pendingAttachments = Math.max(0, state.pendingAttachments - 1);
    renderAttachStrip();
    updateEditor();
  }
}

const hasDraft = () => ($("#editor")?.value.length ?? 0) > 0 || state.attachments.length > 0;

function setDraftIfEmpty(text) {
  const editor = $("#editor");
  if (!editor || hasDraft()) return;
  editor.value = text;
  updateEditor();
}

function stashDraft() {
  const editor = $("#editor");
  if (!editor || !state.sessionId) return;
  state.drafts.set(state.sessionId, { text: editor.value, attachments: state.attachments });
}

function restoreDraft() {
  const editor = $("#editor");
  if (!editor) return;
  const d = state.drafts.get(state.sessionId) || { text: "", attachments: [] };
  editor.value = d.text;
  state.attachments = d.attachments.slice();
  renderAttachStrip();
  updateEditor();
}

function syncComposerRun() {
  const btn = $("#btn-send");
  if (!btn) return;
  btn.innerHTML = state.running
    ? icon("stop", 12)
    : state.sending
      ? `<svg class="spin" viewBox="0 0 16 16" width="14" height="14" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M8 1.6a6.4 6.4 0 1 1-4.5 1.9"/></svg>`
      : icon("arrowUp", 14);
  btn.title = state.running ? "Stop" : "Send (Return)";
  btn.setAttribute("aria-label", state.running ? "Stop" : "Send message");
  updateEditor();
}

async function submitMessage() {
  if (state.running || state.pendingAttachments > 0) return;
  const editor = $("#editor");
  if (!editor || !state.session) return;
  const text = editor.value.trim();
  if (!text && state.attachments.length === 0) return;
  const atts = state.attachments.slice();

  if (state.session.draft) {
    const draftId = state.session.id;
    const adopted = await api("/api/sessions", {
      method: "POST",
      body: {
        workspace: state.session.workspace,
        model: currentModel(),
        title: (text || "New session").split("\n")[0].slice(0, 60)
      }
    }).catch(() => null);
    if (adopted?.id) {
      state.boot.sessions = state.boot.sessions.filter((x) => x.id !== draftId);
      state.drafts.delete(draftId);
      state.sessionId = adopted.id;
      state.session = { messages: [], changes: [], turn: 0, ...adopted };
      state.boot.sessions.unshift(state.session);
      if (state.es) {
        state.es.close();
        state.es = null;
      }
      openEvents(state.sessionId);
    } else {
      delete state.session.draft;
    }
  }

  editor.value = "";
  state.attachments = [];
  renderAttachStrip();
  updateEditor();
  state.sending = true;
  state.running = true;
  syncComposerRun();
  setStatus("Working", false);

  try {
    const r = await api(`/api/sessions/${state.sessionId}/send`, {
      method: "POST",
      body: { text, model: currentModel(), attachments: atts.map((a) => a.path) }
    });
    if (!r.ok) {
      state.running = false;
      state.sending = false;
      syncComposerRun();
      setStatus("", false);
    }
  } catch (e) {
    state.running = false;
    state.sending = false;
    syncComposerRun();
    if (e.status === 404) {
      setStatus("", false);
      toast("That session no longer exists. Starting a new one.");
      await bootstrapSessions();
      newSession();
      const ed = $("#editor");
      ed.value = text;
      updateEditor();
      return;
    }
    setStatus(e.message, true);
    editor.value = text;
    updateEditor();
  }
}

async function bootstrapSessions() {
  const b = await api("/api/bootstrap");
  state.boot.sessions = b.sessions;
  renderSidebar();
}

async function cancelRun() {
  if (!state.sessionId) return;
  await api(`/api/sessions/${state.sessionId}/cancel`, { method: "POST", body: {} });
}

const scrollToBottom = () => {
  const el = $("#transcript-scroll");
  if (el) el.scrollTop = el.scrollHeight;
};

function renderInspectorTabs() {
  const host = $("#inspector-tabs");
  host.innerHTML = INSPECTOR_TABS.map(
    (t, i) =>
      `<button class="icon-tab" data-tab="${i}" title="${esc(t.name)}: ${esc(t.help)}" aria-label="${esc(t.name)}">
           ${icon(t.icon, 18)}<span class="tab-badge hidden"></span>
         </button>`
  ).join("");
  $$(".icon-tab", host).forEach((b) => {
    b.onclick = () => pressTab(Number(b.dataset.tab));
  });
}

function pressTab(i) {
  if (state.inspector === i) closeInspector();
  else openInspector(i);
}

function openInspector(i) {
  state.inspector = i;
  const ins = $("#inspector");
  ins.classList.remove("collapsed");
  ins.innerHTML = inspectorChrome(i);
  if (i === 0) {
    const last = state.session?.changes?.at(-1)?.path;
    if (last) $("#preview-path").value = last;
    $("#preview-path")?.addEventListener("keydown", (ev) => {
      if (ev.key === "Enter") openPreview(ev.target.value);
    });
  }
  syncTabsActive();
  document.body.classList.add("inspector-open");
  refreshInspector();
}

function closeInspector() {
  state.inspector = null;
  const ins = $("#inspector");
  ins.classList.add("collapsed");
  ins.innerHTML = "";
  document.body.classList.remove("inspector-open");
  syncTabsActive();
}

function syncTabsActive() {
  $$(".icon-tab").forEach((b) =>
    b.classList.toggle(
      "active",
      state.inspector !== null && Number(b.dataset.tab) === state.inspector
    )
  );
}

function inspectorChrome(i) {
  const t = INSPECTOR_TABS[i];
  if (i === 0) {
    return `<div class="ins-head"><span class="ins-title">Preview</span>
                  <input class="ins-input" id="preview-path" placeholder="workspace-relative path" spellcheck="false"/></div>
                <div class="ins-body" id="ins-body"></div>`;
  }
  return `<div class="ins-head"><span class="ins-title">${esc(t.name)}</span><span class="ins-sub" id="ins-sub"></span></div>
            <div class="ins-body" id="ins-body"></div>`;
}

function emptyState(iconName, title, sub) {
  return `<div class="ins-empty">
        <span class="ins-empty-icon">${icon(iconName, 26)}</span>
        <span class="ins-empty-title">${esc(title)}</span>
        <span class="ins-empty-sub">${esc(sub)}</span>
      </div>`;
}

function updateReviewBadge(count) {
  const n = count ?? state.session?.changes?.length ?? 0;
  const b = $(".icon-tab[data-tab='1'] .tab-badge");
  if (!b) return;
  b.textContent = n;
  b.classList.toggle("hidden", !n);
}

function refreshInspector() {
  if (state.inspector === null) return;
  if (state.inspector === 1) return refreshReview();
  if (state.inspector === 2) return refreshTerminal();
  if (state.inspector === 3) return refreshTrace();
  if (state.inspector === 0 && $("#preview-path")?.value)
    return openPreview($("#preview-path").value);
}

async function refreshReview() {
  const body = $("#ins-body");
  updateReviewBadge();
  if (!body) return;
  const changes = state.session?.changes ?? [];
  $("#ins-sub").textContent = changes.length
    ? `${changes.length} file${changes.length === 1 ? "" : "s"}`
    : "";
  if (!changes.length) {
    body.innerHTML = emptyState(
      "stack",
      "No changes yet",
      "Files the agent writes or edits appear here, with their diffs."
    );
    return;
  }
  let data;
  try {
    data = await api(`/api/sessions/${state.sessionId}/changes`);
  } catch (e) {
    body.innerHTML = emptyState("warn", "Couldn't load changes", e.message);
    return;
  }
  body.innerHTML = "";
  for (const c of data.changes) {
    const file = document.createElement("div");
    file.className = "review-file";
    const rows = c.rows
      .map((r) =>
        r.kind === "hunk"
          ? `<div class="row-hunk">${esc(r.text)}</div>`
          : r.kind === "add"
            ? `<div class="row-add">${esc(r.text)}</div>`
            : r.kind === "del"
              ? `<div class="row-del">${esc(r.text)}</div>`
              : `<div class="row-ctx">${esc(r.text)}</div>`
      )
      .join("");
    file.innerHTML = `<div class="review-path">${icon("doc", 12)}<span title="${esc(c.path)}">${esc(c.path)}</span></div>
            <div class="review-diff">${rows}</div>`;
    body.appendChild(file);
  }
}

function bashCommands() {
  const out = [];
  for (const m of state.session?.messages ?? []) {
    for (const st of m.steps ?? []) {
      if (st.name !== "bash") continue;
      let p = {};
      try {
        p = JSON.parse(st.payload || "{}");
      } catch {
        p = {};
      }
      out.push({ cmd: p.command || "", out: st.result || "", status: st.status });
    }
  }
  return out;
}

function refreshTerminal() {
  const body = $("#ins-body");
  if (!body) return;
  const cmds = bashCommands();
  $("#ins-sub").textContent = cmds.length
    ? `${cmds.length} command${cmds.length === 1 ? "" : "s"}`
    : "";
  if (!cmds.length) {
    body.innerHTML = emptyState(
      "terminal",
      "No commands yet",
      "Shell commands the agent runs appear here with their output."
    );
    return;
  }
  body.innerHTML = `<div class="terminal-body">${cmds
    .map(
      (c) => `
        <div class="terminal-cmd">
          <div class="t-cmd">${esc(c.cmd)}</div>
          <div class="${c.status === "error" ? "t-err" : "t-out"}">${esc(c.out)}</div>
        </div>`
    )
    .join("")}</div>`;
}

function refreshTrace() {
  const body = $("#ins-body");
  if (!body) return;
  const rows = [];
  for (const m of state.session?.messages ?? []) {
    const time = m.time
      ? new Date(m.time).toLocaleTimeString(undefined, {
          hour: "2-digit",
          minute: "2-digit",
          second: "2-digit"
        })
      : "";
    if (m.role === "user") rows.push({ time, kind: "user", text: m.content.split("\n")[0] });
    if (m.role === "assistant") {
      if (m.reasoning) rows.push({ time, kind: "thinking", text: `${m.reasoning.length} chars` });
      for (const st of m.steps ?? []) rows.push({ time, kind: st.name, text: stepTitle(st) });
      if (m.content) rows.push({ time, kind: "reply", text: `${m.content.length} chars` });
    }
  }
  $("#ins-sub").textContent = rows.length ? `${rows.length} events` : "";
  if (!rows.length) {
    body.innerHTML = emptyState(
      "trace",
      "Nothing traced yet",
      "Each turn's trajectory — prompts, thinking, tool calls, replies — lands here."
    );
    return;
  }
  body.innerHTML = rows
    .map(
      (r) => `
        <div class="trace-row">
          <span class="trace-time">${esc(r.time)}</span>
          <span class="trace-kind">${esc(r.kind)}</span>
          <span class="trace-text">${esc(r.text)}</span>
        </div>`
    )
    .join("");
}

function shortPath(p) {
  const parts = String(p).split("/").filter(Boolean);
  return parts.slice(-2).join("/") || p;
}

async function openPreview(path) {
  if (!path) return;
  if (state.inspector !== 0) openInspector(0);
  state.previewPath = path;
  const input = $("#preview-path");
  if (input) {
    input.value = shortPath(path);
    input.title = path;
  }
  const body = $("#ins-body");
  if (!body) return;
  body.innerHTML = `<pre class="preview-text preview-loading">Loading…</pre>`;
  try {
    const r = await api(
      `/api/preview?sessionId=${state.sessionId}&path=${encodeURIComponent(path)}`
    );
    if (state.previewPath !== path) return;
    body.innerHTML = `<pre class="preview-text${r.binary ? " preview-placeholder" : ""}">${esc(r.content ?? "(missing)")}</pre>`;
  } catch {
    if (state.previewPath !== path) return;
    body.innerHTML = `<pre class="preview-text preview-placeholder">(missing)</pre>`;
  }
}

function wireChrome() {
  $("#btn-sidebar").onclick = toggleSidebar;
  $("#btn-new-session").onclick = newSession;
  $("#btn-plugins").onclick = showPlugins;
  $("#btn-automations").onclick = showAutomations;
  $("#btn-settings").onclick = () => openSettings("general");
  $("#btn-account").onclick = () => openSettings("models");
  $("#crumb-workspace").onclick = chooseWorkspace;
  $("#session-search").addEventListener("input", () => {
    clearTimeout(wireChrome._t);
    wireChrome._t = setTimeout(renderSidebar, 150);
  });
  $("#session-search").addEventListener("focus", () => $(".side-search").classList.add("focused"));
  $("#session-search").addEventListener("blur", () =>
    $(".side-search").classList.remove("focused")
  );
  wireDivider($("#divider-side"), "side");
  wireDivider($("#divider-ins"), "ins");
  wireSettings();
  wireKeys();
  if (innerWidth < 1024) {
    $("#sidebar").classList.add("collapsed");
    document.body.classList.add("sidebar-collapsed");
  }
  addEventListener("resize", updateMetrics);
  addEventListener("resize", () => {
    if (innerWidth < 1024 && !$("#sidebar").classList.contains("collapsed")) {
      $("#sidebar").classList.add("collapsed");
    }
    resizeEditor();
  });
}

function toggleSidebar() {
  const bar = $("#sidebar");
  bar.classList.add("collapsing");
  const collapsed = bar.classList.toggle("collapsed");
  bar.classList.toggle("pinned", !collapsed);
  document.body.classList.toggle("sidebar-collapsed", collapsed);
  setTimeout(() => bar.classList.remove("collapsing"), 280);
  updateMetrics();
}

function wireDivider(el, side) {
  el.addEventListener("pointerdown", (ev) => {
    ev.preventDefault();
    el.classList.add("dragging");
    el.setPointerCapture(ev.pointerId);
    const move = (e2) => {
      if (side === "side") {
        const w = Math.min(360, Math.max(220, e2.clientX));
        document.documentElement.style.setProperty("--side-w", w + "px");
        wireDivider.sideW = w;
        updateMetrics();
      } else {
        const w = Math.min(400, Math.max(240, innerWidth - e2.clientX));
        document.documentElement.style.setProperty("--ins-w", w + "px");
        wireDivider.insW = w;
        updateMetrics();
      }
    };
    const up = () => {
      el.classList.remove("dragging");
      el.removeEventListener("pointermove", move);
      el.removeEventListener("pointerup", up);
      const body = {};
      if (wireDivider.sideW) body.sidebarWidth = Math.round(wireDivider.sideW);
      if (wireDivider.insW) body.inspectorWidth = Math.round(wireDivider.insW);
      if (Object.keys(body).length) api("/api/settings", { method: "POST", body });
    };
    el.addEventListener("pointermove", move);
    el.addEventListener("pointerup", up);
  });
}

function chooseWorkspace() {
  browseDialog("Choose workspace folder", async (path) => {
    await api("/api/settings", { method: "POST", body: { workspace: path } });
    state.boot.settings.workspace = path;
    if (state.session) state.session.workspace = path;
    renderBreadcrumbs();
    if (state.session?.messages.length === 0) renderTranscript();
  });
}

async function showPlugins() {
  const [plugins, slash] = await Promise.all([api("/api/plugins"), Promise.resolve(null)]);
  const body = $("#panel-body");
  body.innerHTML = `
        <h2 class="panel-title">Plugins</h2>
        <p class="panel-intro">Drop a plugin folder into ${esc(state.boot.settings.pluginsDir)}.</p>
        <div id="panel-rows"></div>
        <div class="panel-actions">
          <button class="btn btn-filled" id="pl-reload">${icon("refresh", 13)} Reload plugins</button>
          <span style="flex:1"></span>
          <button class="btn btn-quiet" id="pl-done">Done</button>
        </div>`;
  const rows = $("#panel-rows");
  if (!plugins.plugins.length) {
    rows.innerHTML = `<p class="panel-intro">No plugins installed.</p>`;
  } else {
    for (const p of plugins.plugins) {
      const row = document.createElement("div");
      row.className = "panel-row";
      row.innerHTML = `<span>${icon("puzzle", 15)}</span>
                <div><div class="pr-name">${esc(p.name)}</div>
                <div class="pr-meta">${esc(p.kind)} ${esc(p.version)} · ${p.broken ? "broken: " + esc(p.broken) : esc(p.desc || "")}</div></div>
                <span class="pr-spacer"></span>`;
      const toggle = document.createElement("button");
      toggle.className = "set-toggle" + (p.enabled ? " on" : "");
      toggle.onclick = async () => {
        await api(`/api/plugins/${p.id}/toggle`, { method: "POST", body: { enabled: !p.enabled } });
        showPlugins();
      };
      const del = document.createElement("button");
      del.className = "btn btn-quiet btn-danger";
      del.innerHTML = icon("trash", 13);
      del.onclick = async () => {
        await api(`/api/plugins/${p.id}/uninstall`, { method: "POST" });
        showPlugins();
      };
      row.append(toggle, del);
      rows.appendChild(row);
    }
  }
  $("#pl-reload").onclick = async () => {
    await api("/api/plugins/reload", { method: "POST" });
    showPlugins();
  };
  $("#pl-done").onclick = closePanel;
  openPanel();
}

async function showAutomations() {
  const a = await api("/api/automations");
  const body = $("#panel-body");
  body.innerHTML = `
        <h2 class="panel-title">Automations</h2>
        <p class="panel-intro">Recurring work, handled while Harness is open.</p>
        <div id="panel-rows"></div>
        <div class="panel-actions">
          <button class="btn btn-filled" id="au-new">${icon("plus", 13)} Create a task in chat</button>
          <span style="flex:1"></span>
          <button class="btn btn-quiet" id="au-done">Done</button>
        </div>`;
  const rows = $("#panel-rows");
  if (!a.tasks.length) rows.innerHTML = `<p class="panel-intro">No scheduled tasks.</p>`;
  for (const t of a.tasks) {
    const row = document.createElement("div");
    row.className = "panel-row";
    row.innerHTML = `<span>${icon("clock", 15)}</span>
            <div><div class="pr-name">${esc(t.title)}</div>
            <div class="pr-meta">${esc(t.scheduleSummary)} · next ${t.nextFire ? new Date(t.nextFire).toLocaleString() : "—"}</div></div>
            <span class="pr-spacer"></span>`;
    const toggle = document.createElement("button");
    toggle.className = "set-toggle" + (t.enabled ? " on" : "");
    toggle.onclick = async () => {
      await api(`/api/automations/${t.id}/toggle`, {
        method: "POST",
        body: { enabled: !t.enabled }
      });
      showAutomations();
    };
    const del = document.createElement("button");
    del.className = "btn btn-quiet btn-danger";
    del.innerHTML = icon("trash", 13);
    del.onclick = () =>
      confirmDialog(
        "Delete this automation?",
        `The ${t.title} task stops running. Create tasks again any time by asking in chat.`,
        "Delete",
        async () => {
          await api(`/api/automations/${t.id}`, { method: "DELETE" });
          showAutomations();
        }
      );
    row.append(toggle, del);
    rows.appendChild(row);
  }
  $("#au-new").onclick = () => {
    closePanel();
    newSession();
  };
  $("#au-done").onclick = closePanel;
  openPanel();
}

const openPanel = () => $("#panel-modal").classList.remove("hidden");
const closePanel = () => $("#panel-modal").classList.add("hidden");

function wireSettings() {
  $("#settings-close").onclick = closeSettings;
  $$(".settings-nav-item").forEach((b) => {
    b.onclick = () => {
      state.settingsSection = b.dataset.section;
      renderSettings();
    };
  });
  $("#settings-modal").addEventListener("click", (ev) => {
    if (ev.target.id === "settings-modal") closeSettings();
  });
  $("#panel-modal").addEventListener("click", (ev) => {
    if (ev.target.id === "panel-modal") closePanel();
  });
}

function openSettings(section = "general") {
  state.settingsSection = section;
  $("#settings-modal").classList.remove("hidden");
  renderSettings();
}
const closeSettings = () => $("#settings-modal").classList.add("hidden");

function switchRow(label, hint, on, onChange, disabled = false) {
  return `<div class="set-row">
        <div class="set-label">${esc(label)}${hint ? `<div class="set-hint">${esc(hint)}</div>` : ""}</div>
        <div class="set-control"><button class="set-toggle${on ? " on" : ""}" ${disabled ? "disabled" : ""}></button></div>
      </div>`;
}

function selectRow(label, hint, options, value, id) {
  return `<div class="set-row">
        <div class="set-label">${esc(label)}${hint ? `<div class="set-hint">${esc(hint)}</div>` : ""}</div>
        <div class="set-control"><select class="set-select" id="${id}">${options
          .map(
            ([v, l]) => `<option value="${v}"${v === value ? " selected" : ""}>${esc(l)}</option>`
          )
          .join("")}</select></div>
      </div>`;
}

let settingsExtra = { profiles: [], models: [] };

async function renderSettings() {
  $$(".settings-nav-item").forEach((b) =>
    b.classList.toggle("active", b.dataset.section === state.settingsSection)
  );
  const c = $("#settings-content");
  const s = state.boot.settings;
  const sec = state.settingsSection;

  if (sec === "general") {
    c.innerHTML = `
          <h2 class="settings-h">General</h2>
          <p class="settings-sub">Workspace and appearance.</p>
          <div class="set-row">
            <div class="set-label">Workspace<div class="set-hint">Where the agent reads and writes files.</div></div>
            <div class="set-control"><span class="set-input mono" style="max-width:340px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap">${esc(s.workspace)}</span>
              <button class="btn btn-filled" id="ws-choose">Choose…</button></div>
          </div>
          ${selectRow(
            "Appearance",
            "Match the system, or stay light or dark.",
            [
              ["System", "System"],
              ["Light", "Light"],
              ["Dark", "Dark"]
            ],
            s.appearance,
            "sel-app"
          )}
          `;
    $("#ws-choose").onclick = chooseWorkspace;
    $("#sel-app").onchange = async (e) => {
      await api("/api/settings", { method: "POST", body: { appearance: e.target.value } });
      state.boot.settings.appearance = e.target.value;
      applyAppearance(e.target.value);
    };
  } else if (sec === "models") {
    const st = state.boot.modelState;
    const statusClass = st === "ready" ? "ok" : st === "failed" ? "err" : "";
    const statusText =
      st === "ready"
        ? `Connected · ${state.boot.models.length} models available`
        : st === "loading"
          ? "Fetching available models…"
          : st === "failed"
            ? state.boot.modelError || "Couldn't reach the endpoint"
            : "Add your key to discover available models.";
    const preset = (s.providers || []).find((p) => p.id === s.provider) || { keyHint: "sk-…" };
    const isCustom = s.provider === "custom";
    c.innerHTML = `
          <h2 class="settings-h">Models &amp; API</h2>
          <p class="settings-sub">Connect a provider and choose a model.</p>
          ${selectRow(
            "Provider",
            "Each provider keeps its own key.",
            (s.providers || []).map((p) => [p.id, p.name]),
            s.provider,
            "sel-provider"
          )}
          <div class="set-row">
            <div class="set-label">API key<div class="set-hint">Stored in the OS keychain. Requests go straight to your endpoint.</div></div>
            <div class="set-control"><input class="set-input wide" id="f-key" type="password" placeholder="${esc(preset.keyHint)}" value="${esc(s.apiKey)}"/></div>
          </div>
          <div class="set-row">
            <div class="set-label">Endpoint<div class="set-hint">${isCustom ? "OpenAI-compatible base URL." : "Fixed by the provider."}</div></div>
            <div class="set-control"><input class="set-input wide" id="f-base" value="${esc(s.baseURL)}"${isCustom ? "" : " readonly"}/></div>
          </div>
          <div class="set-row">
            <div class="set-label"><span class="${statusClass === "ok" ? "mono" : ""}" style="color:${statusClass === "ok" ? "var(--success-text)" : statusClass === "err" ? "var(--error-primary)" : "var(--label-tertiary)"}">${esc(statusText)}</span></div>
            <div class="set-control">
              <button class="btn btn-filled" id="btn-refresh-models">Refresh</button>
              <button class="btn btn-primary" id="btn-save-models">Save &amp; fetch</button>
            </div>
          </div>
          <div class="set-section"><div class="set-section-title">Default model</div><div id="model-list">${modelListHtml()}</div></div>
          <div class="set-section"><div class="set-section-title">Dictation</div>
            <div class="set-hint" style="margin-bottom:8px">Runs locally with Whisper. Recordings never leave this machine.</div>
            <div id="dictation-list"></div>
            <div id="dictation-status" class="set-hint" style="margin-top:8px"></div>
          </div>`;
    $("#sel-provider").onchange = async (e) => {
      await api("/api/settings", { method: "POST", body: { provider: e.target.value } });
      const fresh = await api("/api/settings");
      state.boot.settings = fresh;
      await refreshModels();
      renderSettings();
      renderAccount();
      updateChips();
    };
    renderDictationSection();
    $("#btn-save-models").onclick = saveModels;
    $("#btn-refresh-models").onclick = async () => {
      await refreshModels();
      renderSettings();
      renderAccount();
      updateChips();
    };
    $$("#model-list .model-choice").forEach((b) => {
      b.onclick = async () => {
        await api("/api/settings", { method: "POST", body: { model: b.dataset.m } });
        state.boot.settings.model = b.dataset.m;
        renderSettings();
        updateChips();
      };
    });
  } else if (sec === "agent") {
    const prof = state.boot.profiles.find((p) => p.id === s.agentProfile) || state.boot.profiles[0];
    c.innerHTML = `
          <h2 class="settings-h">Agent loop</h2>
          <p class="settings-sub">How much the agent does on its own.</p>
          ${selectRow(
            "Agent profile",
            `Upstream dsh preset, built in as is. ${prof?.capabilitySummary ?? ""}`,
            state.boot.profiles.map((p) => [p.id, p.id]),
            s.agentProfile,
            "sel-profile"
          )}
          ${selectRow(
            "Tool permissions",
            "How much the agent may do without asking.",
            [
              ["Ask", "Ask for everything"],
              ["AutoRead", "Auto-approve reads"],
              ["AutoWrite", "Auto-approve reads + writes"],
              ["Full", "Full autonomy"]
            ],
            s.autonomy,
            "sel-autonomy"
          )}
          <div class="set-section">
            <div class="set-section-title">Sandbox</div>
            ${selectRow(
              "Mode",
              s.sandboxMode !== "FullAccess"
                ? "Where shell commands can make changes. Enforced by the OS, even after you approve a command."
                : "Shell commands run unconfined.",
              [
                ["ReadOnly", "Read-only"],
                ["WorkspaceWrite", "Workspace only"],
                ["FullAccess", "Full access (no sandbox)"]
              ],
              s.sandboxMode,
              "sel-sandbox"
            )}
            <div data-row="secrets">${switchRow(
              "Protect credentials",
              "Block ~/.ssh, ~/.aws, Keychains, mail, browser data.",
              s.sandboxProtectSecrets,
              null,
              s.sandboxMode === "FullAccess"
            )}</div>
            <div data-row="network">${switchRow(
              "Network access",
              "Commands can reach the internet.",
              s.sandboxNetwork,
              null,
              s.sandboxMode === "FullAccess"
            )}</div>
          </div>`;
    $("#sel-profile").onchange = async (e) => {
      await api("/api/settings", { method: "POST", body: { agentProfile: e.target.value } });
      state.boot.settings.agentProfile = e.target.value;
      updateChips();
      renderSettings();
    };
    $("#sel-autonomy").onchange = async (e) => {
      await api("/api/settings", { method: "POST", body: { autonomy: e.target.value } });
      state.boot.settings.autonomy = e.target.value;
      updateChips();
      renderSettings();
    };
    $("#sel-sandbox").onchange = async (e) => {
      await api("/api/settings", { method: "POST", body: { sandboxMode: e.target.value } });
      state.boot.settings.sandboxMode = e.target.value;
      renderSettings();
    };
    $("[data-row='secrets'] .set-toggle").onclick = async () => {
      const next = !state.boot.settings.sandboxProtectSecrets;
      await api("/api/settings", { method: "POST", body: { sandboxProtectSecrets: next } });
      state.boot.settings.sandboxProtectSecrets = next;
      renderSettings();
    };
    $("[data-row='network'] .set-toggle").onclick = async () => {
      const next = !state.boot.settings.sandboxNetwork;
      await api("/api/settings", { method: "POST", body: { sandboxNetwork: next } });
      state.boot.settings.sandboxNetwork = next;
      renderSettings();
    };
  } else if (sec === "computer") {
    renderComputerUseSection(c);
  } else if (sec === "plugins" || sec === "automations") {
    c.innerHTML = `
          <h2 class="settings-h">${sec === "plugins" ? "Plugins" : "Automations"}</h2>
          <p class="settings-sub">${
            sec === "plugins"
              ? "Extensions that add tools and slash commands. Managed in the Plugins panel."
              : "Recurring work the agent handles while Harness is open. Managed in the Automations panel."
          }</p>
          <div class="set-row"><div class="set-label">Open the panel</div>
            <div class="set-control"><button class="btn btn-filled" id="open-panel">Open ${sec === "plugins" ? "Plugins" : "Automations"}</button></div></div>`;
    $("#open-panel").onclick = () => {
      closeSettings();
      sec === "plugins" ? showPlugins() : showAutomations();
    };
  } else if (sec === "log") {
    const n = state.boot.sessions.length;
    const und = state.boot.undecryptable?.length ?? 0;
    c.innerHTML = `
          <h2 class="settings-h">Session log</h2>
          <p class="settings-sub">Where conversations are stored.</p>
          <div class="set-row">
            <div class="set-label">Sessions<div class="set-hint">${n} saved conversation${n === 1 ? "" : "s"}${
              und ? ` · ${und} couldn't be opened (keychain access needed)` : ""
            }.</div></div>
            <div class="set-control"><span class="set-input mono" style="max-width:340px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap">${esc(s.sessionsDir)}</span></div>
          </div>`;
  }
}

async function renderComputerUseSection(c) {
  let mcp = { servers: [], tools: [], computerUseAvailable: false };
  try {
    mcp = await api("/api/mcp");
  } catch {}
  const server = (mcp.servers || []).find((s) => s.name === "computer");
  const available = !!mcp.computerUseAvailable;
  const st = server?.status || "";
  const running = /tool\(s\)/.test(st);
  const failed = st.startsWith("Failed");
  const loaded = (mcp.servers || []).filter((s) => s.enabled).length;

  const status = !available
    ? `<span style="color:var(--error-primary)">cua-driver not found</span>`
    : running
      ? `<span style="color:var(--success-text)">${esc(st)}</span>`
      : failed
        ? `<span style="color:var(--error-primary)">${esc(st)}</span>`
        : server && !server.enabled
          ? `<span style="color:var(--label-tertiary)">Off</span>`
          : `<span style="color:var(--label-tertiary)">${esc(st || "Not set up")}</span>`;

  c.innerHTML = `
      <h2 class="settings-h">Computer use</h2>
      <p class="settings-sub">Lets the agent drive this machine's screen, mouse and windows.</p>
      <div class="set-row">
        <div class="set-label">cua-driver<div class="set-hint">${
          available
            ? "Installed. Screen Recording and Accessibility permissions are granted to the driver, per app."
            : "Install it once with <code>brew install trycua/tap/cua-driver</code>, then reopen Settings."
        }</div></div>
        <div class="set-control">${
          available && !server
            ? `<button class="btn btn-primary" id="cu-setup">Set up</button>`
            : status
        }</div>
      </div>
      ${
        available && server
          ? switchRow(
              "Enable",
              "Off stops the driver and hides its tools from the agent.",
              server.enabled,
              null
            )
          : ""
      }
      ${
        available && server
          ? `
      <div class="set-section">
        <div class="set-section-title">Driver</div>
        <div class="set-hint" style="margin-bottom:8px">
          Give the driver Accessibility and Screen Recording in System Settings &rsaquo; Privacy &amp; Security,
          or run <code>cua-driver permissions grant</code>. Without them the agent can list windows but not act.
        </div>
        <div class="set-row">
          <div class="set-label">Restart<div class="set-hint">Reconnects and re-reads the tool list.</div></div>
          <div class="set-control"><button class="btn btn-filled" id="cu-restart">Restart driver</button></div>
        </div>
      </div>`
          : ""
      }
      <div class="set-section">
        <div class="set-section-title">Other MCP servers</div>
        <div class="set-hint">${loaded} enabled. Agent tools are prefixed <code>mcp__&lt;server&gt;__</code>.</div>
      </div>`;

  if (!available) return;
  $("#cu-setup")?.addEventListener("click", async () => {
    await api("/api/mcp/computer-use", { method: "POST" });
    toast("Starting cua-driver…");
    setTimeout(() => {
      if (state.settingsSection === "computer") renderSettings();
    }, 4000);
  });
  if (!server) return;
  const toggle = c.querySelector("[data-switch] .set-toggle") || c.querySelector(".set-toggle");
  if (toggle) {
    toggle.onclick = async () => {
      await api(`/api/mcp/computer/toggle`, { method: "POST", body: { enabled: !server.enabled } });
      setTimeout(() => {
        if (state.settingsSection === "computer") renderSettings();
      }, 2500);
      renderSettings();
    };
  }
  $("#cu-restart")?.addEventListener("click", async () => {
    await api("/api/mcp/computer/restart", { method: "POST" });
    toast("Restarting the driver…");
    setTimeout(() => {
      if (state.settingsSection === "computer") renderSettings();
    }, 3000);
  });
}

function modelListHtml() {
  const st = state.boot.modelState;
  if (st === "disconnected")
    return `<div class="set-hint">Add your API key above to fetch models.</div>`;
  if (st === "loading") return `<div class="set-hint">Fetching models…</div>`;
  if (st === "failed")
    return `<div class="set-hint" style="color:var(--error-primary)">${esc(state.boot.modelError || "")}</div>`;
  if (!state.boot.models.length)
    return `<div class="set-hint">No models returned by the endpoint.</div>`;
  return `<div class="popup-menu" style="position:static;box-shadow:none;border:0.5px solid var(--border-l2);width:100%">${state.boot.models
    .slice(0, 200)
    .map(
      (m) => `
          <button class="popup-item model-choice${m === state.boot.settings.model ? " checked" : ""}" data-m="${esc(m)}">
            <span class="popup-check">${m === state.boot.settings.model ? icon("check", 12) : ""}</span>
            <span class="popup-label">${esc(m)}</span>
          </button>`
    )
    .join("")}</div>`;
}

async function saveModels() {
  const key = $("#f-key").value.trim();
  const base = $("#f-base").value.trim();
  try {
    const body = { apiKey: key };
    if (state.boot.settings.provider === "custom") body.baseURL = base;
    const r = await api("/api/settings", { method: "POST", body });
    state.boot.settings.apiKey = r.apiKey;
    state.boot.settings.baseURL = r.baseURL;
    if (r.keychainError) toast(r.keychainError);
    await refreshModels();
    renderSettings();
    renderAccount();
    updateChips();
  } catch (e) {
    toast(e.message);
  }
}

function confirmDialog(title, body, okLabel, onOk, danger = false) {
  $("#confirm-title").textContent = title;
  $("#confirm-body").textContent = body;
  const ok = $("#confirm-ok");
  ok.textContent = okLabel;
  ok.className = "btn " + (danger ? "btn-danger" : "btn-primary");
  $("#confirm-modal").classList.remove("hidden");
  const close = () => {
    $("#confirm-modal").classList.add("hidden");
    ok.onclick = null;
    $("#confirm-cancel").onclick = null;
  };
  ok.onclick = async () => {
    close();
    await onOk();
  };
  $("#confirm-cancel").onclick = close;
}

function confirmAsync(title, body, okLabel) {
  return new Promise((resolve) => {
    $("#confirm-title").textContent = title;
    $("#confirm-body").textContent = body;
    const ok = $("#confirm-ok");
    ok.textContent = okLabel;
    ok.className = "btn btn-primary";
    $("#confirm-modal").classList.remove("hidden");
    const close = () => {
      $("#confirm-modal").classList.add("hidden");
      ok.onclick = null;
      $("#confirm-cancel").onclick = null;
    };
    ok.onclick = () => {
      close();
      resolve(true);
    };
    $("#confirm-cancel").onclick = () => {
      close();
      resolve(false);
    };
  });
}

function browseDialog(title, onPick) {
  const modal = document.createElement("div");
  modal.className = "modal";
  modal.innerHTML = `<div class="confirm-card" style="width:520px">
        <div class="confirm-title">${esc(title)}</div>
        <div id="browse-list" style="max-height:320px;overflow-y:auto;margin-bottom:12px"></div>
        <div class="confirm-actions">
          <button class="btn btn-quiet" id="br-cancel">Cancel</button>
          <button class="btn btn-primary" id="br-use">Use this folder</button>
        </div></div>`;
  document.body.appendChild(modal);
  const list = modal.querySelector("#browse-list");
  let current = "";
  async function load(path) {
    const r = await api("/api/fs/browse?path=" + encodeURIComponent(path || ""));
    current = r.path;
    list.innerHTML =
      `<div class="mono" style="font-size:11px;padding:4px 2px 8px;color:var(--label-secondary)">${esc(r.path)}</div>` +
      r.entries
        .filter((e) => e.dir)
        .map(
          (e) =>
            `<button class="popup-item" data-p="${esc(e.path)}"><span class="popup-check">${icon("folder", 13)}</span><span class="popup-label">${esc(e.name)}</span></button>`
        )
        .join("");
    list.querySelectorAll("button").forEach((b) => {
      b.onclick = () => load(b.dataset.p);
    });
  }
  load("");
  modal.querySelector("#br-cancel").onclick = () => modal.remove();
  modal.querySelector("#br-use").onclick = () => {
    const p = current;
    modal.remove();
    onPick(p);
  };
}

function wireKeys() {
  document.addEventListener("keydown", (ev) => {
    if (
      ev.altKey &&
      !ev.metaKey &&
      !ev.ctrlKey &&
      (ev.code === "KeyD" || ev.key === "∂" || ev.key === "d")
    ) {
      ev.preventDefault();
      toggleDictation();
      return;
    }
    if (ev.key !== "Escape") return;
    if (dictation.active) {
      stopDictation();
      return;
    }
    closeSettings();
    closePanel();
    closeMenu();
    $("#confirm-modal").classList.add("hidden");
  });
  matchMedia("(prefers-color-scheme: dark)").addEventListener("change", () =>
    applyAppearance(state.boot?.settings.appearance || "System")
  );
}

boot().catch((e) => {
  document.body.innerHTML = `<pre style="padding:24px">Failed to start: ${esc(e.message)}</pre>`;
});
