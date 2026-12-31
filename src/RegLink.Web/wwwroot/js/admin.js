// RegLink Admin Shell Interactions (zero inline JS, strict CSP compatible)
(() => {
  // Apply CSP-safe team colors from data-team-color attributes
  document.querySelectorAll("[data-team-color]").forEach((el) => {
    const c = el.getAttribute("data-team-color");
    if (c && /^#[0-9A-Fa-f]{6}$/.test(c)) {
      el.style.backgroundColor = c;
      el.style.color = "#ffffff";
    }
  });

  // 1. Mobile sidebar drawer
  const toggleBtn = document.getElementById("sidebarToggle");
  const backdrop = document.getElementById("sidebarBackdrop");
  const closeDrawer = () => document.body.classList.remove("sidebar-open");

  if (toggleBtn) {
    toggleBtn.addEventListener("click", () => document.body.classList.toggle("sidebar-open"));
  }
  if (backdrop) {
    backdrop.addEventListener("click", closeDrawer);
  }

  // 2. Toast notifications (dismiss button + auto-dismiss after 5s)
  document.querySelectorAll(".toast").forEach((toast) => {
    const closeBtn = toast.querySelector(".toast-close");
    const dismiss = () => toast.remove();
    if (closeBtn) closeBtn.addEventListener("click", dismiss);
    window.setTimeout(dismiss, 5200);
  });

  // 3. Copy link button with clipboard fallback
  document.addEventListener("click", async (event) => {
    const copyBtn = event.target.closest("[data-copy-url]");
    if (!copyBtn) return;
    const url = copyBtn.getAttribute("data-copy-url");
    if (!url) return;
    const originalText = copyBtn.textContent;
    try {
      if (navigator.clipboard && window.isSecureContext) {
        await navigator.clipboard.writeText(url);
      } else {
        const temp = document.createElement("textarea");
        temp.value = url;
        temp.setAttribute("readonly", "");
        temp.className = "sr-only";
        document.body.appendChild(temp);
        temp.select();
        document.execCommand("copy");
        document.body.removeChild(temp);
      }
      copyBtn.textContent = "Copied!";
      copyBtn.classList.add("btn-copied");
      window.setTimeout(() => {
        copyBtn.textContent = originalText;
        copyBtn.classList.remove("btn-copied");
      }, 1800);
    } catch {
      window.prompt("Copy this link:", url);
    }
  });

  // 4. Accessible custom confirmation modal (replaces window.confirm)
  const modal = document.getElementById("confirmModal");
  const modalMsg = document.getElementById("confirmModalMessage");
  const modalCancel = document.getElementById("confirmModalCancel");
  const modalOk = document.getElementById("confirmModalOk");
  let pendingForm = null;

  const closeModal = () => {
    if (modal) modal.hidden = true;
    pendingForm = null;
  };

  if (modal && modalMsg && modalCancel && modalOk) {
    modalCancel.addEventListener("click", closeModal);
    modal.addEventListener("click", (e) => {
      if (e.target === modal) closeModal();
    });
    modalOk.addEventListener("click", () => {
      if (pendingForm) {
        const f = pendingForm;
        f.setAttribute("data-confirmed", "true");
        closeModal();
        f.requestSubmit ? f.requestSubmit() : f.submit();
      }
    });
    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape") {
        closeDrawer();
        closeModal();
      }
    });
  }

  document.addEventListener("submit", (event) => {
    const form = event.target.closest("form[data-confirm]");
    if (!form) return;
    if (form.getAttribute("data-confirmed") === "true") {
      form.removeAttribute("data-confirmed");
      return;
    }

    const message = form.getAttribute("data-confirm");
    if (!message) return;

    if (modal && modalMsg) {
      event.preventDefault();
      pendingForm = form;
      modalMsg.textContent = message;
      modal.hidden = false;
      modalOk?.focus();
    } else if (!window.confirm(message)) {
      event.preventDefault();
    }
  });

  // 5. Select-all checkboxes for bulk actions
  document.addEventListener("change", (event) => {
    const selectAll = event.target.closest("[data-select-all]");
    if (!selectAll) return;
    const scope = selectAll.getAttribute("data-select-all");
    document.querySelectorAll(`input[type="checkbox"][data-row-select="${scope}"]`).forEach((cb) => {
      cb.checked = selectAll.checked;
    });
  });

  // 6. Auto-submit page size selector
  document.addEventListener("change", (event) => {
    const sel = event.target.closest("[data-autosubmit]");
    if (sel && sel.form) {
      sel.form.submit();
    }
  });

  // 7. Create/Edit Link — Logo Source Radio Toggle (Use Tournament Logo vs Upload Custom Logo)
  const logoBlock = document.getElementById("logoSelectionBlock");
  if (logoBlock) {
    const tourRadio = document.getElementById("logoSourceTournament");
    const customRadio = document.getElementById("logoSourceCustom");
    const customWrap = document.getElementById("customLogoUploadWrap");
    const customInput = document.getElementById("customLogoInput");
    const tourSelect = document.getElementById("TournamentId");
    const tourPreviewWrap = document.getElementById("tournamentLogoPreviewWrap");
    const tourPreviewImg = document.getElementById("tournamentLogoPreviewImg");
    const tourEmptyHint = document.getElementById("tournamentLogoEmptyHint");
    const withLogoIds = (logoBlock.getAttribute("data-tournaments-with-logo") || "")
      .split(",")
      .map((s) => s.trim())
      .filter(Boolean);

    const syncLogoSource = () => {
      const useCustom = Boolean(customRadio && customRadio.checked);
      if (customWrap) {
        customWrap.hidden = !useCustom;
        customWrap.classList.toggle("is-hidden", !useCustom);
      }
      if (customInput) {
        customInput.disabled = !useCustom;
        if (!useCustom) customInput.value = "";
      }
      if (tourPreviewWrap) {
        tourPreviewWrap.hidden = useCustom;
      }
      if (!useCustom && tourSelect && tourPreviewImg && tourEmptyHint) {
        const selectedId = tourSelect.value;
        const hasLogo = withLogoIds.includes(selectedId);
        if (hasLogo) {
          tourPreviewImg.src = `/t/${encodeURIComponent(selectedId)}/logo`;
          tourPreviewImg.hidden = false;
          tourEmptyHint.hidden = true;
        } else {
          tourPreviewImg.removeAttribute("src");
          tourPreviewImg.hidden = true;
          tourEmptyHint.hidden = false;
        }
      }
    };

    if (tourRadio) tourRadio.addEventListener("change", syncLogoSource);
    if (customRadio) customRadio.addEventListener("change", syncLogoSource);
    if (tourSelect) tourSelect.addEventListener("change", syncLogoSource);
    syncLogoSource();
  }

  // 8. Show/Hide password toggle on Login page
  const pwToggle = document.getElementById("toggleLoginPassword");
  const pwInput = document.querySelector('#loginForm input[name="Password"]');
  if (pwToggle && pwInput) {
    pwToggle.addEventListener("click", () => {
      const show = pwInput.type === "password";
      pwInput.type = show ? "text" : "password";
      pwToggle.setAttribute("aria-label", show ? "Hide password" : "Show password");
      pwToggle.innerHTML = show
        ? '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94"/><path d="M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19"/><line x1="1" y1="1" x2="23" y2="23"/></svg>'
        : '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z"/><circle cx="12" cy="12" r="3"/></svg>';
    });
  }

  // 9. Glossy glassmorphic loading overlay on login + smooth arrival fade-out
  const glossyLoader = document.getElementById("glossyLoader");
  const glossyStatus = document.getElementById("glossyStatus");
  const loginForm = document.getElementById("loginForm");
  const loginSubmitBtn = document.getElementById("loginSubmitBtn");

  const showGlossy = (message) => {
    if (!glossyLoader) return;
    if (glossyStatus && message) glossyStatus.textContent = message;
    glossyLoader.hidden = false;
    window.requestAnimationFrame(() => glossyLoader.classList.add("is-active"));
  };

  if (loginForm && glossyLoader) {
    loginForm.addEventListener("submit", () => {
      const userVal = (loginForm.querySelector('input[name="Username"]')?.value || "").trim();
      const passVal = loginForm.querySelector('input[name="Password"]')?.value || "";
      if (!userVal || !passVal) return;

      if (loginSubmitBtn) loginSubmitBtn.disabled = true;
      try { sessionStorage.setItem("sk_login_transition", "1"); } catch {}
      showGlossy("Verifying credentials…");
      window.setTimeout(() => {
        if (glossyStatus) glossyStatus.textContent = "Preparing SK Solutions workspace…";
      }, 650);
    });
  }

  // 10. Live Fixture Generator preview text (Tournament-scoped Match Center)
  const fxCard = document.getElementById("fixtureGenCard");
  const fxFormat = document.getElementById("fxFormat");
  const fxPreview = document.getElementById("fixturePreviewText");
  if (fxCard && fxFormat && fxPreview) {
    const n = Number(fxCard.getAttribute("data-team-count")) || 0;
    const updateFxPreview = () => {
      const f = Number(fxFormat.value);
      let msg = "";
      if (f === 1) {
        const matches = (n * (n - 1)) / 2;
        const rounds = n % 2 === 0 ? n - 1 : n;
        msg = `${n} teams · Round-Robin League → ${matches} match(es) across ${rounds} balanced round(s).`;
      } else if (f === 2) {
        if (n < 4) {
          msg = `${n} teams → Too small to split into 2 groups; will create ${(n * (n - 1)) / 2} league match(es).`;
        } else {
          const a = Math.ceil(n / 2);
          const b = Math.floor(n / 2);
          const matches = (a * (a - 1)) / 2 + (b * (b - 1)) / 2;
          msg = `${n} teams → Group A (${a}) & Group B (${b}) = ${matches} interleaved group match(es).`;
        }
      } else if (f === 3) {
        const pairs = Math.floor(n / 2);
        const byeNote = n % 2 === 1 ? " (1 team gets a bye)" : "";
        msg = `${n} teams · Knockout Round 1 → ${pairs} elimination match(es)${byeNote}.`;
      } else if (f === 4) {
        msg = "Uses live Points Table → Semi-Final 1 (#1 vs #4) & Semi-Final 2 (#2 vs #3).";
      } else if (f === 5) {
        msg = "Uses live Points Table → Grand Final (#1 vs #2).";
      }
      fxPreview.textContent = msg;
    };
    fxFormat.addEventListener("change", updateFxPreview);
    updateFxPreview();
  }

  // Smooth lazy fade-out when arriving on Dashboard right after signing in
  try {
    if (glossyLoader && sessionStorage.getItem("sk_login_transition") === "1" && !loginForm) {
      sessionStorage.removeItem("sk_login_transition");
      showGlossy("Welcome to SK Solutions…");
      window.setTimeout(() => {
        glossyLoader.classList.add("is-fading");
        window.setTimeout(() => {
          glossyLoader.hidden = true;
          glossyLoader.classList.remove("is-active", "is-fading");
        }, 320);
      }, 550);
    }
  } catch {}
})();
