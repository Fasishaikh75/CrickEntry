// RegLink Public Registration Form - Progressive Enhancement (Works without JS too)
(() => {
  const form = document.getElementById("regForm");
  const slug = document.body.getAttribute("data-slug") || "default";
  const draftKey = `reglink_draft_${slug}`;

  // 1. Scroll progress bar
  const progressBar = document.getElementById("scrollProgressBar");
  if (progressBar) {
    const updateProgress = () => {
      const max = document.documentElement.scrollHeight - window.innerHeight;
      const pct = max > 0 ? Math.min(100, Math.max(0, (window.scrollY / max) * 100)) : 0;
      progressBar.style.width = `${pct.toFixed(1)}%`;
    };
    window.addEventListener("scroll", updateProgress, { passive: true });
    updateProgress();
  }

  // 2. Live countdown using SERVER time offset (immune to wrong phone clocks)
  const cdPanel = document.getElementById("countdownPanel");
  if (cdPanel) {
    const serverNowMs = Number(cdPanel.getAttribute("data-server-now-ms"));
    const expiresMs = Number(cdPanel.getAttribute("data-expires-ms"));
    const offsetMs = serverNowMs - Date.now();
    const elDays = document.getElementById("cdDays");
    const elHours = document.getElementById("cdHours");
    const elMins = document.getElementById("cdMins");
    const elSecs = document.getElementById("cdSecs");
    const elSub = document.getElementById("cdSub");

    let prevSec = -1;
    const pad = (n) => String(n).padStart(2, "0");

    const tick = () => {
      const diff = expiresMs - (Date.now() + offsetMs);
      if (diff <= 0) {
        if (elDays) elDays.textContent = "00";
        if (elHours) elHours.textContent = "00";
        if (elMins) elMins.textContent = "00";
        if (elSecs) elSecs.textContent = "00";
        if (elSub) elSub.textContent = "Registration deadline has passed";
        cdPanel.classList.add("urgent");
        return;
      }

      const totalSec = Math.floor(diff / 1000);
      const d = Math.floor(totalSec / 86400);
      const h = Math.floor((totalSec % 86400) / 3600);
      const m = Math.floor((totalSec % 3600) / 60);
      const s = totalSec % 60;

      if (elDays) elDays.textContent = pad(d);
      if (elHours) elHours.textContent = pad(h);
      if (elMins) elMins.textContent = pad(m);
      if (elSecs && s !== prevSec) {
        elSecs.textContent = pad(s);
        const tile = elSecs.parentElement;
        if (tile) {
          tile.classList.remove("tick");
          void tile.offsetWidth;
          tile.classList.add("tick");
        }
        prevSec = s;
      }

      if (totalSec < 3600) {
        cdPanel.classList.add("urgent");
      }
    };

    tick();
    window.setInterval(tick, 1000);
  }

  // Print / Save Slip buttons (CSP-safe)
  document.querySelectorAll("[data-print-page]").forEach((btn) => {
    btn.addEventListener("click", () => window.print());
  });

  // Clear draft automatically when arriving on success page
  if (document.body.getAttribute("data-clear-draft") === "true") {
    try { localStorage.removeItem(draftKey); } catch {}
    return;
  }

  if (!form) return;

  // 3. Age calculator + automatic category suggestion
  const dobInput = document.getElementById("dobInput");
  const ageOutput = document.getElementById("ageOutput");
  const categorySelect = document.getElementById("categorySelect");
  const ageOnAttr = dobInput ? dobInput.getAttribute("data-age-on") : null;

  const parseDateOnly = (iso) => {
    const parts = (iso || "").split("-").map(Number);
    if (parts.length !== 3 || parts.some(isNaN)) return null;
    return { y: parts[0], m: parts[1], d: parts[2] };
  };

  const calcAge = (dob, asOf) => {
    let age = asOf.y - dob.y;
    if (asOf.m < dob.m || (asOf.m === dob.m && asOf.d < dob.d)) age -= 1;
    return age;
  };

  const updateAgeAndCategory = (autoSelect) => {
    if (!dobInput || !dobInput.value) {
      if (ageOutput) ageOutput.textContent = "";
      return;
    }
    const dob = parseDateOnly(dobInput.value);
    const asOf = parseDateOnly(ageOnAttr);
    if (!dob || !asOf) return;

    const age = calcAge(dob, asOf);
    if (ageOutput) {
      ageOutput.textContent = age >= 0 && age <= 120 ? `Calculated age: ${age} years` : "";
    }

    if (autoSelect && categorySelect) {
      for (const opt of categorySelect.options) {
        if (!opt.value) continue;
        const min = opt.getAttribute("data-min");
        const max = opt.getAttribute("data-max");
        const minOk = !min || age >= Number(min);
        const maxOk = !max || age <= Number(max);
        if (minOk && maxOk) {
          categorySelect.value = opt.value;
          break;
        }
      }
    }
  };

  if (dobInput) {
    dobInput.addEventListener("change", () => updateAgeAndCategory(true));
    updateAgeAndCategory(false);
  }

  // 4. CricHeroes conditional mobile reveal
  const cricWrap = document.getElementById("cricMobileWrap");
  const cricRadios = form.querySelectorAll('input[name="Input.HasCricHeroes"]');
  const syncCric = () => {
    const selected = form.querySelector('input[name="Input.HasCricHeroes"]:checked');
    const show = selected && selected.value === "true";
    if (cricWrap) {
      cricWrap.classList.toggle("is-hidden", !show);
    }
  };
  cricRadios.forEach((r) => r.addEventListener("change", syncCric));
  syncCric();

  // 5. Live Jersey Back Preview
  const nameInput = document.getElementById("tshirtNameInput");
  const numInput = document.getElementById("tshirtNumInput");
  const sizeInput = document.getElementById("tshirtSizeInput");
  const jShirt = document.getElementById("jerseyShirt");
  const jName = document.getElementById("jerseyNamePreview");
  const jNum = document.getElementById("jerseyNumPreview");
  const jSize = document.getElementById("jerseySizePreview");

  const popJersey = () => {
    if (!jShirt) return;
    jShirt.classList.remove("pop");
    void jShirt.offsetWidth;
    jShirt.classList.add("pop");
  };

  const syncJersey = (animate) => {
    if (jName && nameInput) {
      const val = nameInput.value.trim().toUpperCase();
      jName.textContent = val || "YOUR NAME";
    }
    if (jNum && numInput) {
      const val = numInput.value.trim();
      jNum.textContent = val !== "" ? val : "07";
    }
    if (jSize && sizeInput) {
      jSize.textContent = sizeInput.value ? `SIZE ${sizeInput.value}` : "SIZE M";
    }
    if (animate) popJersey();
  };

  if (nameInput) nameInput.addEventListener("input", () => syncJersey(true));
  if (numInput) numInput.addEventListener("input", () => syncJersey(true));
  if (sizeInput) sizeInput.addEventListener("change", () => syncJersey(true));
  syncJersey(false);

  // 6. Client-side canvas compression (max 1280px, JPEG ~0.8, strips EXIF/GPS)
  const formatKb = (bytes) => bytes >= 1024 * 1024
    ? `${(bytes / (1024 * 1024)).toFixed(2)} MB`
    : `${Math.max(1, Math.round(bytes / 1024))} KB`;

  const compressImage = (file, maxSide = 1280, quality = 0.8) =>
    new Promise((resolve) => {
      if (!file || !file.type.startsWith("image/") || file.type === "image/gif") {
        resolve(null);
        return;
      }

      const img = new Image();
      const url = URL.createObjectURL(file);
      img.onload = () => {
        URL.revokeObjectURL(url);
        let { width, height } = img;
        const longest = Math.max(width, height);
        if (longest > maxSide) {
          const scale = maxSide / longest;
          width = Math.round(width * scale);
          height = Math.round(height * scale);
        }

        const canvas = document.createElement("canvas");
        canvas.width = width;
        canvas.height = height;
        const ctx = canvas.getContext("2d");
        if (!ctx) { resolve(null); return; }

        ctx.fillStyle = "#ffffff";
        ctx.fillRect(0, 0, width, height);
        ctx.drawImage(img, 0, 0, width, height);

        canvas.toBlob((blob) => {
          if (!blob) { resolve(null); return; }
          const baseName = file.name.replace(/\.[^.]+$/, "") || "upload";
          const compressedFile = new File([blob], `${baseName}.jpg`, { type: "image/jpeg" });
          resolve(compressedFile);
        }, "image/jpeg", quality);
      };
      img.onerror = () => {
        URL.revokeObjectURL(url);
        resolve(null);
      };
      img.src = url;
    });

  const wireUpload = (inputId, previewId, noteId) => {
    const input = document.getElementById(inputId);
    const preview = previewId ? document.getElementById(previewId) : null;
    const note = noteId ? document.getElementById(noteId) : null;
    if (!input) return;

    input.addEventListener("change", async () => {
      const file = input.files && input.files[0];
      if (!file) {
        if (preview) preview.hidden = true;
        if (note) note.hidden = true;
        return;
      }

      const originalSize = file.size;
      if (file.type.startsWith("image/") && typeof DataTransfer !== "undefined") {
        const compressed = await compressImage(file);
        if (compressed) {
          const dt = new DataTransfer();
          dt.items.add(compressed);
          input.files = dt.files;

          if (preview) {
            preview.src = URL.createObjectURL(compressed);
            preview.hidden = false;
          }
          if (note) {
            note.textContent = `Optimized: ${formatKb(originalSize)} → ${formatKb(compressed.size)} (EXIF/GPS removed)`;
            note.hidden = false;
          }
          return;
        }
      }

      if (preview) preview.hidden = true;
      if (note) {
        note.textContent = `Selected: ${file.name} (${formatKb(originalSize)})`;
        note.hidden = false;
      }
    });
  };

  wireUpload("photoInput", "photoPreviewImg", "photoNote");
  wireUpload("idDocInput", null, "idDocNote");

  // 7. Draft persistence in localStorage (NEVER store files or consent!)
  const persistFields = form.querySelectorAll("[data-draft]");
  const saveDraft = () => {
    try {
      const data = {};
      persistFields.forEach((el) => {
        const key = el.getAttribute("data-draft");
        if (!key) return;
        if (el.type === "radio") {
          if (el.checked) data[key] = el.value;
        } else {
          data[key] = el.value;
        }
      });
      localStorage.setItem(draftKey, JSON.stringify(data));
    } catch {}
  };

  const restoreDraft = () => {
    // Do not overwrite server-returned values on validation error POST.
    if (form.getAttribute("data-has-errors") === "true") return;
    try {
      const raw = localStorage.getItem(draftKey);
      if (!raw) return;
      const data = JSON.parse(raw);
      persistFields.forEach((el) => {
        const key = el.getAttribute("data-draft");
        if (!key || !(key in data)) return;
        if (el.type === "radio") {
          el.checked = el.value === data[key];
        } else if (!el.value) {
          el.value = data[key];
        }
      });
      updateAgeAndCategory(false);
      syncCric();
      syncJersey(false);
    } catch {}
  };

  restoreDraft();
  persistFields.forEach((el) => {
    el.addEventListener("input", saveDraft);
    el.addEventListener("change", saveDraft);
  });

  // 8. Prevent double-submit with loading feedback
  const submitBtn = document.getElementById("submitBtn");
  form.addEventListener("submit", () => {
    saveDraft();
    if (submitBtn && !submitBtn.disabled) {
      submitBtn.disabled = true;
      submitBtn.textContent = "Submitting registration…";
    }
  });
})();
