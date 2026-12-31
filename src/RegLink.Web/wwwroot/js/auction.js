// CricEntry Live Player Auction Controller (Zero inline JS, strict CSP compatible)
(() => {
  const root = document.getElementById("auctionRoot");
  if (!root) return;

  const auctionId = root.getAttribute("data-auction-id");
  const isAdmin = root.getAttribute("data-is-admin") === "true";
  const csrf = document.querySelector('meta[name="csrf-token"]')?.getAttribute("content") || "";

  let state = JSON.parse(document.getElementById("initialAuctionState")?.textContent || "{}");
  let currentBid = state.baseBid || 10;
  let leadingTeamId = null;
  let soundOn = true;

  // DOM refs
  const cntInBowl = document.getElementById("cntInBowl");
  const cntSold = document.getElementById("cntSold");
  const cntUnsold = document.getElementById("cntUnsold");
  const cntRound = document.getElementById("cntRound");
  const bowlStage = document.getElementById("bowlStage");
  const bowlWrap = document.getElementById("bowlWrap");
  const bowlCountBig = document.getElementById("bowlCountBig");
  const dialLabel = document.getElementById("dialLabel");
  const drawEyebrowText = document.getElementById("drawEyebrowText");
  const drawTicker = document.getElementById("drawTicker");
  const tickerText = document.getElementById("tickerText");
  const drawSub = document.getElementById("drawSub");
  const btnMix = document.getElementById("btnMix");
  const btnPick = document.getElementById("btnPick");
  const btnRequeue = document.getElementById("btnRequeue");
  const playerStage = document.getElementById("playerStage");
  const teamsGrid = document.getElementById("teamsGrid");
  const bidAmountEl = document.getElementById("bidAmountEl");
  const bidInput = document.getElementById("bidInput");
  const leaderPill = document.getElementById("leaderPill");
  const bidWarning = document.getElementById("bidWarning");
  const btnSold = document.getElementById("btnSold");
  const btnUnsold = document.getElementById("btnUnsold");
  const btnUndo = document.getElementById("btnUndo");
  const lastSaleText = document.getElementById("lastSaleText");
  const soldOverlay = document.getElementById("soldOverlay");
  const soldDetail = document.getElementById("soldDetail");
  const soldPrice = document.getElementById("soldPrice");
  const aucToast = document.getElementById("aucToast");
  const btnSound = document.getElementById("btnSound");
  const btnFullscreen = document.getElementById("btnFullscreen");

  // Synthesized broadcast sounds (Web Audio API, no MP3 files needed)
  const playTone = (freq, dur, delay = 0, type = "triangle") => {
    if (!soundOn) return;
    try {
      const ctx = new (window.AudioContext || window.webkitAudioContext)();
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = type;
      osc.frequency.value = freq;
      gain.gain.setValueAtTime(0.001, ctx.currentTime + delay);
      gain.gain.exponentialRampToValueAtTime(0.14, ctx.currentTime + delay + 0.02);
      gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + delay + dur);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(ctx.currentTime + delay);
      osc.stop(ctx.currentTime + delay + dur + 0.03);
    } catch {}
  };

  const showError = (msg) => {
    if (!aucToast) return;
    aucToast.textContent = msg;
    aucToast.hidden = false;
    window.setTimeout(() => { aucToast.hidden = true; }, 3800);
  };

  const apiPost = async (action, payload) => {
    const resp = await fetch(`/Admin/Auction/${action}/${auctionId}`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        "RequestVerificationToken": csrf
      },
      body: payload ? JSON.stringify(payload) : "{}"
    });
    const data = await resp.json().catch(() => ({ succeeded: false, errorMessage: "Network error." }));
    if (!resp.ok || !data.succeeded) {
      showError(data.errorMessage || "Action failed.");
      return null;
    }
    return data;
  };

  const esc = (s) => {
    const d = document.createElement("div");
    d.textContent = s ?? "";
    return d.innerHTML;
  };

  const getLeadingTeam = () => (state.teams || []).find((t) => t.teamId === leadingTeamId) || null;

  const updateBidUI = () => {
    if (bidAmountEl) bidAmountEl.textContent = String(currentBid);
    if (bidInput && document.activeElement !== bidInput) bidInput.value = String(currentBid);

    const leader = getLeadingTeam();
    if (leaderPill) {
      if (leader) {
        leaderPill.textContent = `Leading: ${leader.teamName} (${leader.captainName})`;
        leaderPill.style.borderColor = leader.colorHex;
        leaderPill.style.backgroundColor = `${leader.colorHex}33`;
      } else {
        leaderPill.textContent = "Click a team to bid →";
        leaderPill.style.borderColor = "";
        leaderPill.style.backgroundColor = "";
      }
    }

    const short = leader && leader.remainingPoints < currentBid;
    if (bidWarning) {
      if (short) {
        bidWarning.textContent = `Insufficient points! ${leader.teamName} only has ${leader.remainingPoints} pts left.`;
        bidWarning.hidden = false;
      } else {
        bidWarning.hidden = true;
      }
    }

    if (btnSold) btnSold.disabled = !isAdmin || !state.currentLot || !leader || short;

    // Highlight team cards
    document.querySelectorAll(".team-card").forEach((card) => {
      const id = Number(card.getAttribute("data-team-id"));
      const rem = Number(card.getAttribute("data-rem"));
      card.classList.toggle("is-leading", id === leadingTeamId);
      card.classList.toggle("is-short", Boolean(state.currentLot) && rem < currentBid);
    });
  };

  const renderTeams = () => {
    if (!teamsGrid) return;
    teamsGrid.innerHTML = "";
    (state.teams || []).forEach((t) => {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "team-card";
      btn.setAttribute("data-team-id", String(t.teamId));
      btn.setAttribute("data-rem", String(t.remainingPoints));
      if (!isAdmin || !state.currentLot) btn.disabled = !isAdmin;

      const pct = t.startingPoints > 0 ? Math.round((t.remainingPoints / t.startingPoints) * 100) : 0;
      btn.innerHTML = `
        <span class="team-stripe"></span>
        <div>
          <div class="t-name">${esc(t.teamName)}</div>
          <div class="t-cap">Capt: ${esc(t.captainName)} &middot; ${t.playersBought} player(s)</div>
          <progress class="t-progress" value="${pct}" max="100"></progress>
        </div>
        <div class="t-purse">
          <div class="t-rem">${t.remainingPoints}</div>
          <div class="t-rem-lbl">pts left</div>
        </div>
      `;
      const stripe = btn.querySelector(".team-stripe");
      if (stripe && /^#[0-9A-Fa-f]{6}$/.test(t.colorHex)) stripe.style.backgroundColor = t.colorHex;

      if (isAdmin) {
        btn.addEventListener("click", () => {
          if (!state.currentLot) {
            showError("Draw the next player first!");
            return;
          }
          if (t.remainingPoints < currentBid) {
            showError(`${t.teamName} only has ${t.remainingPoints} pts left.`);
            return;
          }
          leadingTeamId = t.teamId;
          playTone(520, 0.08, 0, "sine");
          updateBidUI();
        });
      }
      teamsGrid.appendChild(btn);
    });
  };

  const renderStage = () => {
    const inPool = state.inBowlCount ?? 0;
    if (cntInBowl) cntInBowl.textContent = String(inPool);
    if (cntSold) cntSold.textContent = String(state.soldCount ?? 0);
    if (cntUnsold) cntUnsold.textContent = String(state.unsoldCount ?? 0);
    if (cntRound) cntRound.textContent = String(state.currentRound ?? 1);
    if (bowlCountBig) bowlCountBig.textContent = String(inPool);
    if (bowlWrap) bowlWrap.classList.toggle("is-empty", inPool === 0);
    if (dialLabel) dialLabel.textContent = inPool === 0 ? "POOL EMPTY" : "IN POOL";
    if (drawEyebrowText) {
      drawEyebrowText.textContent = inPool === 0
        ? `ROUND ${state.currentRound ?? 1} · POOL COMPLETE`
        : "NEXT UP · LIVE RANDOM DRAW";
    }
    if (tickerText && (!drawTicker || !drawTicker.classList.contains("is-rolling"))) {
      tickerText.textContent = inPool === 0
        ? ((state.unsoldCount ?? 0) > 0
            ? `${state.unsoldCount} UNSOLD PLAYER(S) READY FOR NEXT ROUND`
            : "ALL PLAYERS AUCTIONED")
        : "READY TO DRAW NEXT PLAYER";
    }
    if (drawSub) {
      drawSub.textContent = inPool === 0
        ? "Bring unsold players back for the next round or review final squads."
        : "Cryptographically random selection · Fair & unbiased";
    }

    if (btnPick) btnPick.disabled = !isAdmin || inPool === 0;
    if (btnMix) btnMix.disabled = !isAdmin || inPool === 0;
    if (btnRequeue) btnRequeue.hidden = !isAdmin || (state.unsoldCount ?? 0) === 0;
    if (btnUndo) btnUndo.disabled = !isAdmin || !state.lastSale;

    if (lastSaleText) {
      if (state.lastSale) {
        lastSaleText.innerHTML = `Last Sold: <strong>${esc(state.lastSale.playerName)}</strong> &rarr; ${esc(state.lastSale.teamName)} for <strong>${state.lastSale.soldPrice} pts</strong>`;
      } else {
        lastSaleText.textContent = "No sales yet — draw the first player to start bidding!";
      }
    }

    const p = state.currentLot;
    if (!p) {
      if (bowlStage) bowlStage.hidden = false;
      if (playerStage) playerStage.hidden = true;
      leadingTeamId = null;
      currentBid = state.baseBid || 10;
    } else {
      if (bowlStage) bowlStage.hidden = true;
      if (playerStage) {
        playerStage.hidden = false;
        playerStage.style.animation = "none";
        void playerStage.offsetWidth;
        playerStage.style.animation = "";
      }
      const setText = (id, val) => { const el = document.getElementById(id); if (el) el.textContent = val; };
      const photo = document.getElementById("pPhoto");
      if (photo) photo.src = p.photoUrl;
      setText("pReg", `REG-${String(p.regNumber).padStart(4, "0")}`);
      setText("pRound", `ROUND ${p.roundNumber}`);
      setText("pRole", p.playerRole);
      setText("pName", p.fullName);
      setText("pCity", p.city || "-");
      setText("pAge", `${p.age} yrs (${p.ageCategory})`);
      setText("pJersey", `${p.tshirtName} #${p.tshirtNumber}`);
      const ach = document.getElementById("pAch");
      if (ach) {
        if (p.achievements) { ach.textContent = `🏆 ${p.achievements}`; ach.hidden = false; }
        else { ach.hidden = true; }
      }
    }

    renderTeams();
    updateBidUI();
  };

  // Broadcast digital shuffle & draw ticker
  const rollLabels = ["BATSMAN", "BOWLER", "ALL-ROUNDER", "WICKET-KEEPER", "SHUFFLING POOL...", "RANDOMIZING..."];
  let rollTimer = null;
  const startRoll = (frames, finalText) => {
    if (rollTimer) window.clearInterval(rollTimer);
    if (drawTicker) drawTicker.classList.add("is-rolling");
    let step = 0;
    rollTimer = window.setInterval(() => {
      if (tickerText) tickerText.textContent = frames[step % frames.length];
      playTone(420 + (step % 4) * 55, 0.04, 0, "sine");
      step += 1;
    }, 95);
    return () => {
      if (rollTimer) { window.clearInterval(rollTimer); rollTimer = null; }
      if (drawTicker) drawTicker.classList.remove("is-rolling");
      if (tickerText && finalText) tickerText.textContent = finalText;
    };
  };

  if (btnMix && bowlWrap) {
    btnMix.addEventListener("click", () => {
      btnMix.disabled = true;
      bowlWrap.classList.add("mixing");
      const stopRoll = startRoll(rollLabels, "POOL SHUFFLED · READY TO DRAW");
      window.setTimeout(() => {
        bowlWrap.classList.remove("mixing");
        stopRoll();
        playTone(620, 0.09, 0, "sine");
        btnMix.disabled = (state.inBowlCount ?? 0) === 0;
      }, 950);
    });
  }

  if (btnPick) {
    btnPick.addEventListener("click", async () => {
      btnPick.disabled = true;
      if (btnMix) btnMix.disabled = true;
      if (bowlWrap) bowlWrap.classList.add("mixing");
      const stopRoll = startRoll(["SCANNING POOL...", "SELECTING BATSMAN?", "SELECTING BOWLER?", "SELECTING ALL-ROUNDER?", "LOCKING IN PLAYER..."], "PLAYER LOCKED!");
      await new Promise((r) => window.setTimeout(r, 880));
      const res = await apiPost("PickChit");
      if (bowlWrap) bowlWrap.classList.remove("mixing");
      stopRoll();
      if (res && res.state) {
        state = res.state;
        currentBid = state.baseBid || 10;
        leadingTeamId = null;
        playTone(660, 0.14, 0, "sine");
        playTone(880, 0.22, 0.12, "sine");
        renderStage();
      } else {
        const empty = (state.inBowlCount ?? 0) === 0;
        btnPick.disabled = empty;
        if (btnMix) btnMix.disabled = empty;
        if (tickerText) tickerText.textContent = empty ? "ALL PLAYERS AUCTIONED" : "READY TO DRAW NEXT PLAYER";
      }
    });
  }

  document.querySelectorAll("[data-bid-inc]").forEach((btn) => {
    btn.addEventListener("click", () => {
      const inc = Number(btn.getAttribute("data-bid-inc")) || 0;
      currentBid = Math.max(0, currentBid + inc);
      playTone(580, 0.06, 0, "sine");
      updateBidUI();
    });
  });

  if (bidInput) {
    bidInput.addEventListener("input", () => {
      const val = Number(bidInput.value);
      if (!Number.isNaN(val) && val >= 0) {
        currentBid = Math.floor(val);
        updateBidUI();
      }
    });
  }

  const btnResetBid = document.getElementById("btnResetBid");
  if (btnResetBid) {
    btnResetBid.addEventListener("click", () => {
      currentBid = state.baseBid || 10;
      updateBidUI();
    });
  }

  if (btnSold) {
    btnSold.addEventListener("click", async () => {
      if (!state.currentLot || !leadingTeamId) return;
      btnSold.disabled = true;
      const res = await apiPost("Sold", {
        lotId: state.currentLot.lotId,
        teamId: leadingTeamId,
        price: currentBid
      });
      if (res && res.state) {
        const info = res.saleInfo;
        playTone(523, 0.14, 0, "triangle");
        playTone(659, 0.14, 0.11, "triangle");
        playTone(784, 0.35, 0.22, "triangle");

        if (soldOverlay && info) {
          soldDetail.textContent = `${info.playerName} → ${info.teamName}`;
          soldPrice.textContent = `SOLD FOR ${info.soldPrice} POINTS`;
          soldOverlay.hidden = false;
          window.setTimeout(() => { soldOverlay.hidden = true; }, 2100);
        }

        state = res.state;
        renderStage();
      } else {
        updateBidUI();
      }
    });
  }

  if (btnUnsold) {
    btnUnsold.addEventListener("click", async () => {
      if (!state.currentLot) return;
      btnUnsold.disabled = true;
      const res = await apiPost("Unsold", { lotId: state.currentLot.lotId });
      btnUnsold.disabled = false;
      if (res && res.state) {
        playTone(210, 0.25, 0, "sawtooth");
        state = res.state;
        renderStage();
      }
    });
  }

  if (btnUndo) {
    btnUndo.addEventListener("click", async () => {
      const res = await apiPost("Undo");
      if (res && res.state) {
        state = res.state;
        leadingTeamId = null;
        currentBid = res.saleInfo?.soldPrice ?? state.baseBid ?? 10;
        renderStage();
      }
    });
  }

  if (btnRequeue) {
    btnRequeue.addEventListener("click", async () => {
      const res = await apiPost("RequeueUnsold");
      if (res && res.state) {
        state = res.state;
        renderStage();
      }
    });
  }

  if (btnSound) {
    btnSound.addEventListener("click", () => {
      soundOn = !soundOn;
      btnSound.textContent = soundOn ? "🔊 Sound" : "🔇 Muted";
    });
  }

  if (btnFullscreen) {
    btnFullscreen.addEventListener("click", () => {
      if (!document.fullscreenElement) {
        document.documentElement.requestFullscreen?.();
      } else {
        document.exitFullscreen?.();
      }
    });
  }

  renderStage();
})();
