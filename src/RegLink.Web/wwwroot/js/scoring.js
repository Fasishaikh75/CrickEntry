// CricEntry Live Cricket Scoring Engine (Admin Scorer + Public Auto-Polling TV Scoreboard)
// Zero inline JS — 100% strict CSP compatible
(() => {
  const root = document.getElementById("scorerRoot");
  if (!root) return;

  const mode = root.getAttribute("data-mode") || "public";
  const matchId = root.getAttribute("data-match-id");
  const publicCode = root.getAttribute("data-public-code");
  const isAdmin = root.getAttribute("data-is-admin") === "true";
  const csrf = document.querySelector('meta[name="csrf-token"]')?.getAttribute("content") || "";

  let state = JSON.parse(document.getElementById("initialScoreState")?.textContent || "{}");
  let soundOn = true;
  let lastKnownTotalBalls = null;
  let lastKnownScoreKey = "";
  let creaseModalMode = "all";

  // Broadcast Sound FX (Web Audio API)
  const playTone = (freq, dur, delay = 0, type = "triangle", gainPeak = 0.14) => {
    if (!soundOn) return;
    try {
      const ctx = new (window.AudioContext || window.webkitAudioContext)();
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = type;
      osc.frequency.value = freq;
      gain.gain.setValueAtTime(0.001, ctx.currentTime + delay);
      gain.gain.exponentialRampToValueAtTime(gainPeak, ctx.currentTime + delay + 0.02);
      gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + delay + dur);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(ctx.currentTime + delay);
      osc.stop(ctx.currentTime + delay + dur + 0.03);
    } catch {}
  };

  const playEventSound = (banner) => {
    if (banner === "FOUR") { playTone(523, 0.12, 0); playTone(659, 0.18, 0.1); playTone(784, 0.25, 0.2); }
    else if (banner === "SIX") { playTone(523, 0.1, 0); playTone(659, 0.1, 0.09); playTone(784, 0.12, 0.18); playTone(1046, 0.4, 0.28); }
    else if (banner === "WICKET") { playTone(210, 0.18, 0, "sawtooth", 0.16); playTone(145, 0.35, 0.15, "sawtooth", 0.14); }
    else if (banner === "MATCH_WIN") { [523, 659, 784, 1046].forEach((f, i) => playTone(f, 0.32, i * 0.12, "triangle", 0.16)); }
    else { playTone(460, 0.05, 0, "sine", 0.08); }
  };

  const showToast = (msg) => {
    const el = document.getElementById("scToast");
    if (!el) return;
    el.textContent = msg;
    el.hidden = false;
    window.setTimeout(() => { el.hidden = true; }, 3800);
  };

  // Dramatic Broadcast Celebration Overlay (4 / 6 / WICKET / OVER / WIN)
  let fxTimer = null;
  const triggerCelebration = (banner, subText) => {
    const overlay = document.getElementById("fxOverlay");
    const stamp = document.getElementById("fxStamp");
    const sub = document.getElementById("fxSub");
    if (!overlay || !stamp || !banner || banner === "UNDO") return;

    const map = {
      FOUR: { cls: "fx-four", text: "FOUR!", sub: subText || "CRACKING BOUNDARY!", ms: 1550, shake: false },
      SIX: { cls: "fx-six", text: "MAXIMUM 6!", sub: subText || "OUT OF THE PARK!", ms: 1850, shake: false },
      WICKET: { cls: "fx-wicket", text: "WICKET!", sub: subText || "TIMBER! BIG BREAKTHROUGH!", ms: 1900, shake: true },
      OVER: { cls: "fx-over", text: "END OF OVER", sub: subText || "Select next bowler", ms: 1300, shake: false },
      INNINGS_BREAK: { cls: "fx-over", text: "INNINGS BREAK", sub: subText || "Target set — start 2nd innings!", ms: 2100, shake: false },
      MATCH_WIN: { cls: "fx-win", text: "MATCH OVER!", sub: state.resultText || subText || "", ms: 2900, shake: false }
    };
    const cfg = map[banner];
    if (!cfg) return;

    playEventSound(banner);
    overlay.className = `fx-overlay ${cfg.cls}`;
    stamp.textContent = cfg.text;
    if (sub) sub.textContent = cfg.sub;
    overlay.hidden = false;

    if (cfg.shake) {
      document.body.classList.remove("sc-shake");
      void document.body.offsetWidth;
      document.body.classList.add("sc-shake");
    }

    if (fxTimer) window.clearTimeout(fxTimer);
    fxTimer = window.setTimeout(() => { overlay.hidden = true; }, cfg.ms);
  };
  document.getElementById("fxOverlay")?.addEventListener("click", (e) => {
    e.currentTarget.hidden = true;
    if (fxTimer) { window.clearTimeout(fxTimer); fxTimer = null; }
  });

  const esc = (s) => {
    const d = document.createElement("div");
    d.textContent = s ?? "";
    return d.innerHTML;
  };

  const getActiveInnings = (s) => (s.currentInningsNo === 2 ? s.innings2 : s.innings1) || s.innings1 || null;

  const apiPost = async (action, payload) => {
    const resp = await fetch(`/Admin/Scoring/${action}/${matchId}`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "RequestVerificationToken": csrf
      },
      body: payload ? JSON.stringify(payload) : "{}"
    });
    const data = await resp.json().catch(() => ({ succeeded: false, errorMessage: "Network error." }));
    if (!resp.ok || !data.succeeded) {
      showToast(data.errorMessage || "Action failed.");
      return null;
    }
    return data;
  };

  const renderScorecardTable = (inn) => {
    if (!inn) return "";
    const batRows = (inn.batters || []).map((b) => `
      <tr>
        <td>
          <strong>${esc(b.name)}${b.isOnStrike ? " *" : ""}</strong>
          <div class="sc-dismiss">${esc(b.dismissalText)}</div>
        </td>
        <td class="num"><strong>${b.runs}</strong></td>
        <td class="num">${b.balls}</td>
        <td class="num">${b.fours}</td>
        <td class="num">${b.sixes}</td>
        <td class="num">${Number(b.strikeRate).toFixed(1)}</td>
      </tr>`).join("");

    const bowlRows = (inn.bowlers || []).map((bw) => `
      <tr>
        <td><strong>${esc(bw.name)}</strong></td>
        <td class="num">${esc(bw.overs)}</td>
        <td class="num">${bw.maidens}</td>
        <td class="num">${bw.runs}</td>
        <td class="num"><strong>${bw.wickets}</strong></td>
        <td class="num">${Number(bw.economy).toFixed(2)}</td>
      </tr>`).join("");

    const fowHtml = (inn.fallOfWickets || []).length > 0
      ? `<div class="fow-row"><span class="over-lbl">FOW:</span>${inn.fallOfWickets.map((f) => `<span class="fow-chip">${f.wicketNo}-${f.runs} (${esc(f.playerName)}, ${esc(f.overLabel)})</span>`).join("")}</div>`
      : "";

    return `
      <section class="sc-card">
        <h2 class="sc-sec-title"><span>${esc(inn.battingTeamName)} — ${inn.runs}/${inn.wickets} (${esc(inn.overs)} ov)</span><span>Extras: ${inn.extras}</span></h2>
        <div class="sc-table-wrap">
          <table class="sc-table">
            <thead><tr><th>Batter</th><th class="num">R</th><th class="num">B</th><th class="num">4s</th><th class="num">6s</th><th class="num">SR</th></tr></thead>
            <tbody>${batRows || '<tr><td colspan="6">No batting data yet.</td></tr>'}</tbody>
          </table>
        </div>
        ${fowHtml}
        <h2 class="sc-sec-title sc-sec-title-spaced"><span>Bowling — ${esc(inn.bowlingTeamName)}</span></h2>
        <div class="sc-table-wrap">
          <table class="sc-table">
            <thead><tr><th>Bowler</th><th class="num">O</th><th class="num">M</th><th class="num">R</th><th class="num">W</th><th class="num">Econ</th></tr></thead>
            <tbody>${bowlRows || '<tr><td colspan="6">No bowling data yet.</td></tr>'}</tbody>
          </table>
        </div>
      </section>`;
  };

  const render = (popScore = false) => {
    const active = getActiveInnings(state);
    const statusLabel = state.status === 2 ? "LIVE" : state.status === 3 ? "COMPLETED" : "SCHEDULED";
    const statusBadge = document.getElementById("statusBadge");
    if (statusBadge) {
      statusBadge.innerHTML = `${state.status === 2 ? '<span class="sc-dot"></span>' : ''}${statusLabel}`;
    }

    const tossCard = document.getElementById("tossCard");
    if (tossCard) tossCard.hidden = state.status !== 1;

    const waitingCard = document.getElementById("waitingCard");
    if (waitingCard) waitingCard.hidden = state.status !== 1;

    const tossText = document.getElementById("tossText");
    if (tossText) tossText.textContent = state.tossSummary || `${state.venue} · ${state.oversPerInnings} Overs`;

    const battingName = document.getElementById("battingTeamName");
    const battingSwatch = document.getElementById("battingSwatch");
    if (active) {
      if (battingName) battingName.textContent = `${active.battingTeamName} (${active.inningsNo === 1 ? "1st Inn" : "2nd Inn"})`;
      if (battingSwatch && /^#[0-9A-Fa-f]{6}$/.test(active.battingTeamColor)) battingSwatch.style.backgroundColor = active.battingTeamColor;
    } else {
      if (battingName) battingName.textContent = `${state.teamAName} vs ${state.teamBName}`;
    }

    const scoreEl = document.getElementById("scoreMainNum");
    const oversEl = document.getElementById("scoreOvers");
    if (scoreEl) {
      scoreEl.textContent = active ? `${active.runs}/${active.wickets}` : "0/0";
      if (popScore) {
        scoreEl.classList.remove("is-pop");
        void scoreEl.offsetWidth;
        scoreEl.classList.add("is-pop");
      }
    }
    if (oversEl) oversEl.textContent = active ? `(${active.overs} / ${state.oversPerInnings} ov)` : `(0.0 / ${state.oversPerInnings} ov)`;

    const ratesEl = document.getElementById("scoreRates");
    if (ratesEl) {
      if (active) {
        const parts = [`CRR: <strong>${Number(active.runRate).toFixed(2)}</strong>`, `Extras: <strong>${active.extras}</strong>`];
        if (active.targetRuns) parts.push(`Target: <strong>${active.targetRuns}</strong>`);
        if (state.innings1 && state.currentInningsNo === 2) {
          parts.push(`${esc(state.innings1.battingTeamName)}: <strong>${state.innings1.runs}/${state.innings1.wickets} (${esc(state.innings1.overs)})</strong>`);
        }
        ratesEl.innerHTML = parts.join(" &middot; ");
      } else {
        ratesEl.textContent = "Waiting for toss…";
      }
    }

    const chaseBar = document.getElementById("chaseBar");
    if (chaseBar) {
      if (state.status === 2 && state.currentInningsNo === 2 && active?.targetRuns && state.runsNeeded !== null) {
        chaseBar.textContent = `Need ${state.runsNeeded} run(s) off ${state.ballsRemaining} ball(s) · RRR: ${Number(state.requiredRunRate || 0).toFixed(2)}`;
        chaseBar.hidden = false;
      } else {
        chaseBar.hidden = true;
      }
    }

    const resultBar = document.getElementById("resultBar");
    if (resultBar) {
      if (state.status === 3 && state.resultText) {
        resultBar.textContent = `🏆 ${state.resultText}`;
        resultBar.hidden = false;
      } else {
        resultBar.hidden = true;
      }
    }

    // Both-teams mini match strip (CricHeroes-style side-by-side summary)
    const matchStrip = document.getElementById("matchStrip");
    if (matchStrip) {
      const innFor = (teamId) => {
        if (state.innings2 && state.innings2.battingTeamId === teamId) return state.innings2;
        if (state.innings1 && state.innings1.battingTeamId === teamId) return state.innings1;
        return null;
      };
      const renderTeamPill = (id, name, color) => {
        const inn = innFor(id);
        const isBat = active && active.battingTeamId === id && state.status === 2;
        const scoreHtml = inn
          ? `${inn.runs}/${inn.wickets} <small>(${esc(inn.overs)})</small>`
          : `<small>Yet to bat</small>`;
        const safeColor = /^#[0-9A-Fa-f]{6}$/.test(color || "") ? color : "#16a34a";
        return `
          <div class="ms-team ${isBat ? "is-batting" : ""}">
            <span class="ms-name"><span class="sc-team-swatch" data-swatch="${esc(safeColor)}"></span>${esc(name)}</span>
            <span class="ms-score">${scoreHtml}</span>
          </div>`;
      };
      matchStrip.innerHTML = renderTeamPill(state.teamAId, state.teamAName, state.teamAColor) +
                             renderTeamPill(state.teamBId, state.teamBName, state.teamBColor);
      matchStrip.querySelectorAll("[data-swatch]").forEach((sw) => {
        sw.style.backgroundColor = sw.getAttribute("data-swatch");
      });
    }

    // Recent balls mini timeline (helps mobile viewers catch up fast)
    const recentStrip = document.getElementById("recentStrip");
    const recentBallsEl = document.getElementById("recentBalls");
    if (recentStrip && recentBallsEl) {
      const rec = active?.recentBalls || [];
      if (rec.length > 0 && rec.length > (active?.currentOverBalls?.length || 0)) {
        recentBallsEl.innerHTML = rec.map((b) => `<span class="ball-chip tone-${esc(b.tone)}">${esc(b.label)}</span>`).join("");
        recentStrip.hidden = false;
      } else {
        recentStrip.hidden = true;
      }
    }

    // This Over chips
    const overBalls = document.getElementById("overBalls");
    if (overBalls) {
      const balls = active?.currentOverBalls || [];
      overBalls.innerHTML = balls.length > 0
        ? balls.map((b) => `<span class="ball-chip tone-${esc(b.tone)}">${esc(b.label)}</span>`).join("")
        : '<span class="sc-toss">Waiting for first ball…</span>';
    }

    // Crease visibility & content
    const creaseSection = document.getElementById("creaseSection");
    if (creaseSection) creaseSection.hidden = !active;

    const battersBox = document.getElementById("activeBattersBox");
    if (battersBox && active) {
      const atCrease = (active.batters || []).filter((b) => b.isAtCrease);
      if (atCrease.length === 0) {
        battersBox.innerHTML = '<div class="sc-toss">No batters selected yet.</div>';
      } else {
        battersBox.innerHTML = atCrease.map((b) => `
          <div class="crease-row ${b.isOnStrike ? "is-strike" : ""}">
            <div class="crease-name">${b.isOnStrike ? '<span class="strike-star">★</span>' : ''}${esc(b.name)}</div>
            <div class="crease-figs">${b.runs} <span>(${b.balls})</span> <span>${b.fours}×4 ${b.sixes}×6</span> <span>SR ${Number(b.strikeRate).toFixed(0)}</span></div>
          </div>`).join("");
      }
    }

    const bowlerBox = document.getElementById("activeBowlerBox");
    if (bowlerBox && active) {
      const curBowl = (active.bowlers || []).find((bw) => bw.isCurrent);
      bowlerBox.innerHTML = curBowl
        ? `<div class="crease-row is-strike">
             <div class="crease-name">⚾ ${esc(curBowl.name)}</div>
             <div class="crease-figs">${curBowl.wickets}/${curBowl.runs} <span>(${esc(curBowl.overs)})</span> <span>Ec ${Number(curBowl.economy).toFixed(2)}</span></div>
           </div>`
        : '<div class="sc-toss">Select next bowler to continue.</div>';
    }

    // Scorer pad & completion bar
    const padSec = document.getElementById("scorerPadSection");
    if (padSec) padSec.hidden = state.status !== 2;

    const doneBar = document.getElementById("completedUndoBar");
    if (doneBar) doneBar.hidden = state.status !== 3;

    const readyToBowl = state.status === 2 && !state.needsOpeners && !state.needsNewBatter && !state.needsNewBowler;
    document.querySelectorAll(".pad-btn").forEach((b) => { b.disabled = !readyToBowl; });
    const hint = document.getElementById("padStatusHint");
    if (hint) {
      if (state.needsOpeners) hint.textContent = "Pick Opening Batters & Bowler ↑";
      else if (state.needsNewBatter) hint.textContent = "Wicket! Pick Next Batter ↑";
      else if (state.needsNewBowler) hint.textContent = "Over Complete! Pick Next Bowler ↑";
      else hint.textContent = "Tap a run or event";
    }

    // Full scorecard tab (public view)
    const fullBox = document.getElementById("fullScorecardBox");
    if (fullBox) {
      const html = [renderScorecardTable(state.innings1), renderScorecardTable(state.innings2)].filter(Boolean).join("");
      fullBox.innerHTML = html || '<section class="sc-card"><p class="sc-toss">Scorecard will appear once the match starts.</p></section>';
    }

    // Track current ball key for public polling celebrations
    if (active) {
      lastKnownTotalBalls = active.recentBalls?.length ? active.recentBalls[active.recentBalls.length - 1].sequenceNo : 0;
      lastKnownScoreKey = `${state.currentInningsNo}-${active.runs}-${active.wickets}-${active.legalBalls}`;
    }
  };

  // Fill <select> options
  const fillSelect = (id, list, selectedId, includeEmpty) => {
    const el = document.getElementById(id);
    if (!el) return;
    el.innerHTML = includeEmpty ? '<option value="">-- Select --</option>' : "";
    (list || []).forEach((p) => {
      const opt = document.createElement("option");
      opt.value = String(p.registrationId);
      opt.textContent = `${p.fullName}${p.isCaptain ? " (C)" : ""} · ${p.playerRole}`;
      if (selectedId && p.registrationId === selectedId) opt.selected = true;
      el.appendChild(opt);
    });
  };

  const openCreaseModal = (focusMode) => {
    creaseModalMode = focusMode;
    const active = getActiveInnings(state);
    if (!active) return;

    const modal = document.getElementById("creaseModal");
    const title = document.getElementById("creaseModalTitle");
    const sWrap = document.getElementById("selStrikerWrap");
    const nsWrap = document.getElementById("selNonStrikerWrap");
    const bWrap = document.getElementById("selBowlerWrap");

    const availableBatters = (state.battingSquad || []).filter((p) => !p.isOut);
    fillSelect("selStriker", availableBatters, active.strikerRegId, true);
    fillSelect("selNonStriker", availableBatters, active.nonStrikerRegId, true);
    fillSelect("selBowler", state.bowlingSquad || [], active.bowlerRegId, true);

    if (sWrap) sWrap.hidden = focusMode === "bowler";
    if (nsWrap) nsWrap.hidden = focusMode === "bowler";
    if (bWrap) bWrap.hidden = focusMode === "batters";
    if (title) title.textContent = focusMode === "bowler" ? "Select Bowler" : focusMode === "batters" ? "Select Batters" : "Select Openers & Bowler";
    if (modal) modal.hidden = false;
  };

  const maybePromptCrease = () => {
    if (!isAdmin || mode !== "scorer" || state.status !== 2) return;
    if (state.needsOpeners) openCreaseModal("all");
    else if (state.needsNewBatter) openCreaseModal("batters");
    else if (state.needsNewBowler) openCreaseModal("bowler");
  };

  // Tabs (public view)
  document.querySelectorAll(".sc-tab").forEach((tab) => {
    tab.addEventListener("click", () => {
      document.querySelectorAll(".sc-tab").forEach((t) => t.classList.remove("is-active"));
      tab.classList.add("is-active");
      const name = tab.getAttribute("data-tab");
      const tLive = document.getElementById("tabLive");
      const tCard = document.getElementById("tabScorecard");
      if (tLive) tLive.hidden = name !== "live";
      if (tCard) tCard.hidden = name !== "scorecard";
    });
  });

  // Sound toggle
  const btnSound = document.getElementById("btnSound");
  if (btnSound) {
    btnSound.addEventListener("click", () => {
      soundOn = !soundOn;
      btnSound.textContent = soundOn ? "🔊 Sound" : "🔇 Muted";
    });
  }

  // ===== ADMIN SCORER CONTROLS =====
  if (mode === "scorer" && isAdmin) {
    const btnStart = document.getElementById("btnStartMatch");
    if (btnStart) {
      btnStart.addEventListener("click", async () => {
        const res = await apiPost("Start", {
          tossWinnerTeamId: Number(document.getElementById("tossWinner")?.value),
          tossDecision: Number(document.getElementById("tossDecision")?.value)
        });
        if (res?.state) {
          state = res.state;
          render();
          maybePromptCrease();
        }
      });
    }

    document.querySelectorAll("[data-run]").forEach((btn) => {
      btn.addEventListener("click", async () => {
        const runs = Number(btn.getAttribute("data-run"));
        const res = await apiPost("Ball", { runsOffBat: runs, extraType: 0, extraRuns: 0, isWicket: false, wicketType: 0 });
        if (res?.state) {
          state = res.state;
          render(true);
          if (res.eventBanner) triggerCelebration(res.eventBanner);
          else playEventSound("RUN");
          window.setTimeout(maybePromptCrease, res.eventBanner ? 950 : 120);
        }
      });
    });

    document.getElementById("btnPickBatters")?.addEventListener("click", () => openCreaseModal("batters"));
    document.getElementById("btnPickBowler")?.addEventListener("click", () => openCreaseModal("bowler"));
    document.getElementById("btnCloseCrease")?.addEventListener("click", () => { document.getElementById("creaseModal").hidden = true; });
    document.getElementById("btnSaveCrease")?.addEventListener("click", async () => {
      const payload = {};
      if (creaseModalMode !== "bowler") {
        const s = Number(document.getElementById("selStriker")?.value) || null;
        const ns = Number(document.getElementById("selNonStriker")?.value) || null;
        if (s) payload.strikerRegId = s;
        if (ns) payload.nonStrikerRegId = ns;
      }
      if (creaseModalMode !== "batters") {
        const b = Number(document.getElementById("selBowler")?.value) || null;
        if (b) payload.bowlerRegId = b;
      }
      const res = await apiPost("SetCrease", payload);
      if (res?.state) {
        document.getElementById("creaseModal").hidden = true;
        state = res.state;
        render();
      }
    });

    document.getElementById("btnSwapStrike")?.addEventListener("click", async () => {
      const active = getActiveInnings(state);
      if (!active?.strikerRegId || !active?.nonStrikerRegId) return;
      const res = await apiPost("SetCrease", {
        strikerRegId: active.nonStrikerRegId,
        nonStrikerRegId: active.strikerRegId
      });
      if (res?.state) { state = res.state; render(); }
    });

    // Extras modal
    document.getElementById("btnOpenExtra")?.addEventListener("click", () => { document.getElementById("extraModal").hidden = false; });
    document.getElementById("btnCloseExtra")?.addEventListener("click", () => { document.getElementById("extraModal").hidden = true; });
    document.getElementById("btnSaveExtra")?.addEventListener("click", async () => {
      const res = await apiPost("Ball", {
        extraType: Number(document.getElementById("exType")?.value),
        extraRuns: Number(document.getElementById("exRuns")?.value) || 1,
        runsOffBat: Number(document.getElementById("exBatRuns")?.value) || 0,
        isWicket: false,
        wicketType: 0
      });
      if (res?.state) {
        document.getElementById("extraModal").hidden = true;
        state = res.state;
        render(true);
        if (res.eventBanner) triggerCelebration(res.eventBanner);
        window.setTimeout(maybePromptCrease, res.eventBanner ? 900 : 120);
      }
    });

    // Wicket modal
    document.getElementById("btnOpenWicket")?.addEventListener("click", () => {
      const active = getActiveInnings(state);
      if (!active) return;
      const onCrease = (state.battingSquad || []).filter((p) => p.registrationId === active.strikerRegId || p.registrationId === active.nonStrikerRegId);
      fillSelect("wkOut", onCrease, active.strikerRegId, false);
      fillSelect("wkFielder", state.bowlingSquad || [], null, true);
      document.getElementById("wicketModal").hidden = false;
    });
    document.getElementById("btnCloseWicket")?.addEventListener("click", () => { document.getElementById("wicketModal").hidden = true; });
    document.getElementById("btnSaveWicket")?.addEventListener("click", async () => {
      const res = await apiPost("Ball", {
        runsOffBat: Number(document.getElementById("wkRuns")?.value) || 0,
        extraType: 0,
        extraRuns: 0,
        isWicket: true,
        wicketType: Number(document.getElementById("wkType")?.value),
        dismissedRegId: Number(document.getElementById("wkOut")?.value) || null,
        fielderRegId: Number(document.getElementById("wkFielder")?.value) || null
      });
      if (res?.state) {
        document.getElementById("wicketModal").hidden = true;
        state = res.state;
        render(true);
        triggerCelebration(res.eventBanner || "WICKET");
        window.setTimeout(maybePromptCrease, 1050);
      }
    });

    const handleUndo = async () => {
      const res = await apiPost("Undo");
      if (res?.state) { state = res.state; render(); }
    };
    document.getElementById("btnUndoBall")?.addEventListener("click", handleUndo);
    document.getElementById("btnUndoFinal")?.addEventListener("click", handleUndo);

    document.getElementById("btnEndInnings")?.addEventListener("click", async () => {
      if (!window.confirm("End the current innings now?")) return;
      const res = await apiPost("EndInnings");
      if (res?.state) {
        state = res.state;
        render();
        if (res.eventBanner) triggerCelebration(res.eventBanner);
        window.setTimeout(maybePromptCrease, 1100);
      }
    });
  }

  // ===== PUBLIC AUTO-POLLING (every 3 seconds) =====
  if (mode === "public" && publicCode) {
    window.setInterval(async () => {
      if (state.status === 3) return;
      try {
        const resp = await fetch(`/score/${encodeURIComponent(publicCode)}/data`, { cache: "no-store" });
        if (!resp.ok) return;
        const fresh = await resp.json();
        const prevAct = getActiveInnings(state);
        const newAct = getActiveInnings(fresh);
        const prevKey = lastKnownScoreKey;
        const newSeq = newAct?.recentBalls?.length ? newAct.recentBalls[newAct.recentBalls.length - 1].sequenceNo : 0;
        const isNewBall = lastKnownTotalBalls !== null && newSeq > lastKnownTotalBalls;
        const lastTone = isNewBall ? newAct.recentBalls[newAct.recentBalls.length - 1].tone : null;
        const justWon = state.status !== 3 && fresh.status === 3;

        state = fresh;
        const newKey = newAct ? `${fresh.currentInningsNo}-${newAct.runs}-${newAct.wickets}-${newAct.legalBalls}` : "";
        render(newKey !== prevKey);

        if (justWon) triggerCelebration("MATCH_WIN");
        else if (isNewBall && lastTone === "wicket") triggerCelebration("WICKET");
        else if (isNewBall && lastTone === "six") triggerCelebration("SIX");
        else if (isNewBall && lastTone === "four") triggerCelebration("FOUR");
      } catch {}
    }, 3000);
  }

  render(false);
  if (mode === "scorer" && isAdmin && state.status === 2) {
    window.setTimeout(maybePromptCrease, 300);
  }
})();
