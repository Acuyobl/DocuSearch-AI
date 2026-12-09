(() => {
  "use strict";

  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  const scenes = [...document.querySelectorAll(".scene")];
  const chapters = [...document.querySelectorAll(".chapter")];
  const progressFill = document.getElementById("progress-fill");
  const tourFill = document.getElementById("tour-fill");
  const progressBar = document.querySelector(".scene-progress");
  const currentLabel = document.getElementById("current-label");
  const currentIndex = document.getElementById("current-index");
  const nextLabel = document.getElementById("next-label");
  const nextButton = document.querySelector('[data-action="next"]');
  const playButton = document.querySelector('[data-action="toggle"]');
  const muteButton = document.querySelector('[data-action="mute"]');
  const labels = chapters.map((chapter) => chapter.querySelector(".chapter-label").textContent.trim());
  const durations = scenes.map((scene) => Number(scene.dataset.duration) || 11000);
  const audioFiles = scenes.map((scene) => scene.dataset.audio || "");

  const audio = new Audio();
  audio.preload = "none";

  let index = 0;
  let playing = false;
  let started = false;
  let muted = false;
  let audioReady = true;
  let elapsed = 0;
  let previousFrame = 0;
  let frameId = 0;
  let lastRatio = 0;

  const playIcon = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m8 5 11 7-11 7z" fill="currentColor"/></svg>';
  const pauseIcon = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 5h3v14H8zM14 5h3v14h-3z" fill="currentColor"/></svg>';
  const arrowIcon = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 5 7 7-7 7" fill="none" stroke="currentColor" stroke-width="1.7"/></svg>';

  /* ——— Entrada escalonada ——— */
  const staggerGroups = ".scene-copy, .flows, .chain, .swaps, .uses-list, .pledges, .toggle, .caps, .pv-grid, .keep-list, .gate-flow, .track, .cost-grid, .risks, .dq, .order, .outcomes";
  scenes.forEach((scene) => {
    scene.querySelectorAll(staggerGroups).forEach((group) => {
      [...group.children].forEach((child, i) => {
        child.classList.add("rv");
        child.style.setProperty("--d", (i * 70) + "ms");
      });
    });
    scene.querySelectorAll(".ms-hero, .leak-map, .model-board, .ph-panels").forEach((el) => {
      el.classList.add("rv", "rv-late");
    });
  });

  /* ——— Pasos interactivos (steppers) ——— */
  const steppers = scenes.map((scene) => [...scene.querySelectorAll("[data-stepper]")].map(createStepper));

  function createStepper(root) {
    const steps = [...root.querySelectorAll("[data-step]")];
    const panels = [...root.querySelectorAll("[data-panel]")];
    const st = {
      root, steps, panels,
      n: Math.max(steps.length, panels.length),
      stage: -1,
      user: false,
      timer: 0,
      start: Number(root.dataset.syncStart) || 0.1,
      interval: Number(root.dataset.interval) || 3400
    };
    steps.forEach((step, i) => {
      step.addEventListener("click", () => {
        st.user = true;
        stopAuto(st);
        if (root.classList.contains("glossary-scene")) {
          flipCard(st, i);
          return;
        }
        setStage(st, i);
      });
    });
    return st;
  }

  function setStage(st, i, force = false) {
    if (i === st.stage && !force) return;
    st.stage = i;
    st.root.dataset.stage = String(i);
    for (let k = 0; k < st.n; k++) st.root.classList.toggle("at-" + k, k <= i);
    const mark = (el, k) => {
      el.classList.toggle("is-on", k === i);
      el.classList.toggle("is-past", k < i);
      if (el.matches("button")) el.setAttribute("aria-pressed", k === i ? "true" : "false");
    };
    st.steps.forEach(mark);
    st.panels.forEach(mark);
    const active = st.panels[i];
    if (active) active.querySelectorAll("[data-type]").forEach(typeIn);
    st.root.dispatchEvent(new CustomEvent("stage", { detail: i }));
  }

  function flipCard(st, i) {
    if (!st.root.classList.contains("user")) {
      st.steps.forEach((card) => card.classList.toggle("is-flipped", card.classList.contains("is-on") || card.classList.contains("is-past")));
      st.root.classList.add("user");
    }
    st.steps[i].classList.toggle("is-flipped");
  }

  function stopAuto(st) {
    clearInterval(st.timer);
    st.timer = 0;
  }

  function startAuto(st) {
    stopAuto(st);
    if (st.user || playing) return;
    st.timer = setInterval(() => {
      if (playing || st.user) return stopAuto(st);
      setStage(st, (st.stage + 1) % st.n);
    }, st.interval);
  }

  function resetSteppers(sceneIndex) {
    steppers.forEach((list, i) => list.forEach((st) => {
      stopAuto(st);
      if (i !== sceneIndex) return;
      st.user = false;
      st.root.classList.remove("user");
      st.steps.forEach((el) => el.classList.remove("is-flipped"));
      setStage(st, 0, true);
      if (!playing) startAuto(st);
    }));
  }

  function syncSteppers(ratio) {
    (steppers[index] || []).forEach((st) => {
      if (st.user) return;
      const span = Math.max(0.2, 0.96 - st.start);
      const stage = Math.max(0, Math.min(st.n - 1, Math.floor(((ratio - st.start) / span) * st.n)));
      setStage(st, stage);
    });
  }

  /* ——— Máquina de escribir ——— */
  function typeIn(el) {
    if (!el.dataset.full) el.dataset.full = el.textContent.trim();
    const full = el.dataset.full;
    clearInterval(el._typing);
    if (reduceMotion) { el.textContent = full; return; }
    let i = 0;
    el.textContent = "";
    el.classList.add("is-typing");
    el._typing = setInterval(() => {
      i += 2;
      el.textContent = full.slice(0, i);
      if (i >= full.length) {
        clearInterval(el._typing);
        el.classList.remove("is-typing");
      }
    }, 22);
  }

  /* ——— Números vivos ——— */
  const vecGrid = document.querySelector("[data-ticker-grid]");
  if (vecGrid) {
    for (let i = 0; i < 40; i++) vecGrid.appendChild(document.createElement("span"));
  }
  const rnd = () => (Math.random() * 2 - 1).toFixed(2).replace("-", "−");
  setInterval(() => {
    const scene = scenes[index];
    if (!scene || reduceMotion) return;
    scene.querySelectorAll("[data-ticker]").forEach((el) => {
      el.textContent = "[" + [rnd(), rnd(), rnd(), rnd(), rnd()].join(", ") + ", …]";
    });
    scene.querySelectorAll("[data-ticker-grid] span").forEach((cell) => {
      if (Math.random() < 0.35) {
        const v = rnd();
        cell.textContent = v;
        cell.style.setProperty("--a", String(Math.abs(parseFloat(v.replace("−", "-")))));
      }
    });
  }, 180);
  scenes.forEach((scene) => scene.querySelectorAll("[data-ticker-grid] span").forEach((cell) => { cell.textContent = rnd(); }));

  /* ——— Laboratorio LLM ——— */
  const llmLab = document.querySelector(".llm-lab");
  if (llmLab) {
    const out = llmLab.querySelector("[data-llm-out]");
    const cands = [...llmLab.querySelectorAll("[data-llm-cands] li")];
    const choose = (li) => {
      cands.forEach((c) => c.classList.toggle("is-chosen", c === li));
      out.textContent = li ? li.querySelector("span").textContent + "." : "…";
      out.classList.toggle("is-filled", Boolean(li));
    };
    llmLab.addEventListener("stage", (event) => choose(event.detail >= 2 ? cands[0] : null));
    llmLab.querySelector("[data-llm-sample]").addEventListener("click", () => {
      const st = steppers.flat().find((s) => s.root === llmLab);
      st.user = true;
      stopAuto(st);
      if (st.stage < 2) setStage(st, 2);
      let roll = Math.random() * 100;
      const pick = cands.find((c) => (roll -= Number(c.dataset.p)) <= 0) || cands[0];
      llmLab.classList.remove("is-rolling");
      void llmLab.offsetWidth;
      llmLab.classList.add("is-rolling");
      setTimeout(() => choose(pick), 380);
    });
  }

  /* ——— Contadores ——— */
  function runCounters(scene) {
    scene.querySelectorAll("[data-count]").forEach((el) => {
      const target = Number(el.dataset.count);
      const t0 = performance.now();
      const step = (now) => {
        const k = Math.min(1, (now - t0) / 900);
        el.textContent = String(Math.round(target * (1 - Math.pow(1 - k, 3))));
        if (k < 1) requestAnimationFrame(step);
      };
      requestAnimationFrame(step);
    });
  }

  /* ——— Reproducción ——— */
  function labelFor(value) {
    return labels[value] || "Recorrido";
  }

  function updateProgress() {
    const audioDuration = Number.isFinite(audio.duration) ? audio.duration : 0;
    const ratio = audioReady && audioDuration > 0 && audio.dataset.scene === String(index)
      ? Math.min(1, audio.currentTime / audioDuration)
      : playing
        ? Math.min(1, elapsed / (durations[index] || 1))
        : 0;
    lastRatio = ratio;
    const percent = Math.round(ratio * 100);
    progressFill.style.width = percent + "%";
    progressBar.setAttribute("aria-valuenow", String(percent));
    tourFill.style.width = ((index + ratio) / scenes.length * 100).toFixed(2) + "%";
    chapters[index]?.style.setProperty("--p", String(ratio));
    if (playing) syncSteppers(ratio);
  }

  function setPlayingIcon() {
    playButton.innerHTML = playing ? pauseIcon : playIcon;
    playButton.setAttribute("aria-label", playing ? "Pausar narración" : "Reproducir narración");
    playButton.classList.toggle("is-playing", playing);
  }

  function updateMeta() {
    currentLabel.textContent = labelFor(index);
    currentIndex.textContent = String(index).padStart(2, "0") + " / " + String(scenes.length - 1).padStart(2, "0");
    if (!started && index === 0) {
      nextLabel.textContent = "Pulsa comenzar";
      nextButton.innerHTML = "Comenzar " + arrowIcon;
      return;
    }
    if (index === scenes.length - 1) {
      nextLabel.textContent = "Fin del recorrido";
      nextButton.innerHTML = 'Reiniciar <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 10a8 8 0 1 1 2 6" fill="none" stroke="currentColor" stroke-width="1.7"/><path d="M4 4v6h6" fill="none" stroke="currentColor" stroke-width="1.7"/></svg>';
    } else {
      nextLabel.textContent = "Siguiente: " + labelFor(index + 1);
      nextButton.innerHTML = "Siguiente " + arrowIcon;
    }
  }

  function stopTimer() {
    if (frameId) cancelAnimationFrame(frameId);
    frameId = 0;
    previousFrame = 0;
  }

  function startTimer() {
    if (!playing) return;
    stopTimer();
    previousFrame = performance.now();
    const tick = (now) => {
      if (!playing) return;
      const delta = now - previousFrame;
      previousFrame = now;
      if (!audioReady) elapsed += delta;
      updateProgress();
      if (!audioReady && elapsed >= durations[index]) {
        advance(1);
        return;
      }
      frameId = requestAnimationFrame(tick);
    };
    frameId = requestAnimationFrame(tick);
  }

  function playAudio(reset = false) {
    const file = audioFiles[index];
    if (!file) {
      audioReady = false;
      return;
    }
    if (reset || audio.dataset.scene !== String(index)) {
      audio.dataset.scene = String(index);
      audio.src = file;
      audio.currentTime = 0;
    }
    audio.muted = muted;
    audioReady = true;
    audio.play().catch(() => {
      audioReady = false;
      startTimer();
    });
  }

  function show(nextIndex, options = {}) {
    const safeIndex = Math.max(0, Math.min(scenes.length - 1, nextIndex));
    const previous = index;
    index = safeIndex;
    started = started || options.started === true;
    elapsed = 0;
    scenes.forEach((scene, i) => {
      const active = i === index;
      if (!active && i === previous && previous !== index && !reduceMotion) {
        scene.classList.add("is-leaving");
        setTimeout(() => scene.classList.remove("is-leaving"), 520);
      }
      scene.classList.toggle("is-active", active);
      scene.setAttribute("aria-hidden", active ? "false" : "true");
      scene.inert = !active;
    });
    chapters.forEach((chapter, i) => {
      const active = i === index;
      chapter.classList.toggle("is-active", active);
      chapter.classList.toggle("is-done", i < index);
      chapter.setAttribute("aria-current", active ? "step" : "false");
      if (!active) chapter.style.removeProperty("--p");
    });
    chapters[index]?.scrollIntoView({ block: "nearest", behavior: reduceMotion ? "auto" : "smooth" });
    resetSteppers(index);
    runCounters(scenes[index]);
    updateMeta();
    updateProgress();
    setPlayingIcon();
    if (playing) {
      playAudio();
      startTimer();
    } else {
      audio.pause();
      stopTimer();
    }
    if (options.focus) document.getElementById("stage").focus({ preventScroll: true });
  }

  function finish() {
    playing = false;
    stopTimer();
    audio.pause();
    setPlayingIcon();
    updateProgress();
    nextLabel.textContent = "Fin del recorrido";
  }

  function advance(direction) {
    if (index === scenes.length - 1 && direction > 0) {
      finish();
      return;
    }
    show(index + direction, { started: true, focus: true });
  }

  function play() {
    if (playing) return;
    started = true;
    playing = true;
    elapsed = 0;
    steppers[index].forEach((st) => { stopAuto(st); });
    setPlayingIcon();
    updateMeta();
    if (!audioReady || audio.dataset.scene !== String(index)) playAudio(true);
    else {
      audio.muted = muted;
      audio.play().catch(() => {
        audioReady = false;
        startTimer();
      });
    }
    startTimer();
  }

  function pause() {
    playing = false;
    stopTimer();
    audio.pause();
    setPlayingIcon();
    updateProgress();
    steppers[index].forEach(startAuto);
  }

  function toggle() {
    if (playing) {
      pause();
      return;
    }
    if (index === scenes.length - 1) show(0, { started: true });
    play();
  }

  function replay() {
    started = true;
    if (!playing) {
      playing = true;
      setPlayingIcon();
      updateMeta();
    }
    resetSteppers(index);
    audioReady = true;
    playAudio(true);
    startTimer();
  }

  function toggleMute() {
    muted = !muted;
    audio.muted = muted;
    muteButton.setAttribute("aria-pressed", muted ? "true" : "false");
    muteButton.setAttribute("aria-label", muted ? "Activar narración" : "Silenciar narración");
    muteButton.title = muted ? "Activar narración" : "Silenciar narración";
  }

  audio.addEventListener("ended", () => {
    if (!playing) return;
    if (index < scenes.length - 1) advance(1);
    else finish();
  });
  audio.addEventListener("error", () => {
    audioReady = false;
    if (playing) startTimer();
  });

  document.addEventListener("click", (event) => {
    const action = event.target.closest("[data-action]")?.dataset.action;
    if (!action) return;
    if (action === "start") {
      show(0, { started: true, focus: true });
      play();
    } else if (action === "next") {
      if (index === scenes.length - 1) {
        pause();
        show(0, { started: false });
        return;
      }
      const shouldResume = playing;
      pause();
      advance(1);
      if (shouldResume) play();
    } else if (action === "prev") {
      const shouldResume = playing;
      pause();
      advance(-1);
      if (shouldResume) play();
    } else if (action === "toggle") {
      toggle();
    } else if (action === "replay") {
      replay();
    } else if (action === "mute") {
      toggleMute();
    } else if (action === "fullscreen") {
      if (!document.fullscreenElement) document.documentElement.requestFullscreen?.().catch(() => {});
      else document.exitFullscreen?.();
    }
  });

  document.querySelectorAll("[data-go]").forEach((element) => {
    element.addEventListener("click", () => {
      const target = Number(element.dataset.go);
      pause();
      show(target, { started: target > 0, focus: true });
      if (target > 0) play();
    });
  });

  document.addEventListener("keydown", (event) => {
    const tag = event.target.tagName;
    if (tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT") return;
    const onStepButton = event.target.closest?.("[data-step], [data-llm-sample]");
    if (event.key === "ArrowRight" || event.key === "PageDown") {
      event.preventDefault();
      pause();
      advance(1);
    } else if (event.key === "ArrowLeft" || event.key === "PageUp") {
      event.preventDefault();
      pause();
      advance(-1);
    } else if ((event.key === " " && !onStepButton) || event.key.toLowerCase() === "p") {
      event.preventDefault();
      toggle();
    }
  });

  /* ——— Movimiento: cursor, parallax e inclinación ——— */
  const demo = document.getElementById("demo");
  let mouseX = window.innerWidth / 2;
  let mouseY = window.innerHeight / 2;
  if (!reduceMotion) {
    window.addEventListener("pointermove", (event) => {
      mouseX = event.clientX;
      mouseY = event.clientY;
      demo.style.setProperty("--mx", mouseX + "px");
      demo.style.setProperty("--my", mouseY + "px");
      const nx = mouseX / window.innerWidth - 0.5;
      const ny = mouseY / window.innerHeight - 0.5;
      scenes[index].querySelectorAll("[data-parallax] [data-depth]").forEach((el) => {
        const depth = Number(el.dataset.depth);
        el.style.setProperty("--px", (-nx * depth).toFixed(1) + "px");
        el.style.setProperty("--py", (-ny * depth).toFixed(1) + "px");
      });
    }, { passive: true });

    document.querySelectorAll(".tilt").forEach((el) => {
      el.addEventListener("pointermove", (event) => {
        const box = el.getBoundingClientRect();
        const x = (event.clientX - box.left) / box.width - 0.5;
        const y = (event.clientY - box.top) / box.height - 0.5;
        el.style.setProperty("--ry", (x * 7).toFixed(2) + "deg");
        el.style.setProperty("--rx", (-y * 7).toFixed(2) + "deg");
        el.style.setProperty("--gx", ((x + 0.5) * 100).toFixed(1) + "%");
        el.style.setProperty("--gy", ((y + 0.5) * 100).toFixed(1) + "%");
      });
      el.addEventListener("pointerleave", () => {
        el.style.setProperty("--rx", "0deg");
        el.style.setProperty("--ry", "0deg");
      });
    });
  }

  /* ——— Fondo: red de nodos ——— */
  const canvas = document.getElementById("bg-net");
  const ctx = canvas?.getContext("2d");
  if (ctx) {
    const nodes = [];
    let w = 0;
    let h = 0;
    const dpr = Math.min(2, window.devicePixelRatio || 1);
    const resize = () => {
      w = canvas.clientWidth;
      h = canvas.clientHeight;
      canvas.width = w * dpr;
      canvas.height = h * dpr;
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
      const count = Math.round(Math.min(70, (w * h) / 26000));
      nodes.length = 0;
      for (let i = 0; i < count; i++) {
        nodes.push({ x: Math.random() * w, y: Math.random() * h, vx: (Math.random() - 0.5) * 0.22, vy: (Math.random() - 0.5) * 0.22, r: Math.random() * 1.4 + 0.6 });
      }
    };
    const draw = () => {
      ctx.clearRect(0, 0, w, h);
      for (const n of nodes) {
        if (!reduceMotion) {
          n.x += n.vx; n.y += n.vy;
          if (n.x < 0 || n.x > w) n.vx *= -1;
          if (n.y < 0 || n.y > h) n.vy *= -1;
          const dx = mouseX - n.x;
          const dy = mouseY - n.y;
          const d2 = dx * dx + dy * dy;
          if (d2 < 32000) { n.x -= dx * 0.004; n.y -= dy * 0.004; }
        }
      }
      for (let i = 0; i < nodes.length; i++) {
        const a = nodes[i];
        for (let j = i + 1; j < nodes.length; j++) {
          const b = nodes[j];
          const dist = Math.hypot(a.x - b.x, a.y - b.y);
          if (dist < 140) {
            ctx.strokeStyle = "rgba(158, 228, 198," + (0.11 * (1 - dist / 140)).toFixed(3) + ")";
            ctx.lineWidth = 1;
            ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.stroke();
          }
        }
        ctx.fillStyle = "rgba(243, 236, 223, 0.32)";
        ctx.beginPath(); ctx.arc(a.x, a.y, a.r, 0, Math.PI * 2); ctx.fill();
      }
      if (!reduceMotion && !document.hidden) requestAnimationFrame(draw);
    };
    resize();
    window.addEventListener("resize", resize);
    document.addEventListener("visibilitychange", () => { if (!document.hidden && !reduceMotion) requestAnimationFrame(draw); });
    requestAnimationFrame(draw);
  }

  /* ——— Lista de decisiones: marcar como resuelta ——— */
  document.querySelectorAll("[data-check]").forEach((item) => {
    item.addEventListener("click", () => {
      item.classList.toggle("is-checked");
      const list = item.closest(".scene");
      const done = list.querySelectorAll("[data-check].is-checked").length;
      list.querySelectorAll("[data-dq-done]").forEach((el) => { el.textContent = String(done); });
      list.classList.toggle("dq-all", done === list.querySelectorAll("[data-check]").length);
    });
  });

  /* ——— Enlace directo a una escena: index.html#6 ——— */
  const fromHash = () => {
    const target = Number(location.hash.slice(1));
    return Number.isInteger(target) && target > 0 && target < scenes.length ? target : 0;
  };
  window.addEventListener("hashchange", () => {
    pause();
    show(fromHash(), { started: fromHash() > 0 });
  });

  const initial = fromHash();
  show(initial, { started: initial > 0 });
})();
