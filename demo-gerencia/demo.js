(() => {
  "use strict";

  const scenes = [...document.querySelectorAll(".scene")];
  const chapters = [...document.querySelectorAll(".chapter")];
  const progressFill = document.getElementById("progress-fill");
  const progressBar = document.querySelector(".scene-progress");
  const currentLabel = document.getElementById("current-label");
  const currentIndex = document.getElementById("current-index");
  const nextLabel = document.getElementById("next-label");
  const nextButton = document.querySelector('[data-action="next"]');
  const playButton = document.querySelector('[data-action="toggle"]');
  const labels = chapters.map((chapter) => chapter.querySelector(".chapter-label").textContent.trim());
  const durations = scenes.map((scene) => Number(scene.dataset.duration) || 11000);

  let index = 0;
  let playing = false;
  let started = false;
  let elapsed = 0;
  let previousFrame = 0;
  let frameId = 0;

  const playIcon = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m8 5 11 7-11 7z" fill="currentColor"/></svg>';
  const pauseIcon = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 5h3v14H8zM14 5h3v14h-3z" fill="currentColor"/></svg>';

  function labelFor(value) {
    return labels[value] || "Recorrido";
  }

  function updateProgress() {
    const duration = durations[index] || 1;
    const percent = playing ? Math.min(100, (elapsed / duration) * 100) : 0;
    progressFill.style.width = percent + "%";
    progressBar.setAttribute("aria-valuenow", String(Math.round(percent)));
  }

  function setPlayingIcon() {
    playButton.innerHTML = playing ? pauseIcon : playIcon;
    playButton.setAttribute("aria-label", playing ? "Pausar demo" : "Reproducir demo");
    playButton.classList.toggle("is-playing", playing);
  }

  function updateMeta() {
    currentLabel.textContent = labelFor(index);
    currentIndex.textContent = String(index).padStart(2, "0") + " / " + String(scenes.length - 1).padStart(2, "0");
    if (!started && index === 0) {
      nextLabel.textContent = "Pulsa comenzar";
      nextButton.innerHTML = 'Comenzar <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 5 7 7-7 7" fill="none" stroke="currentColor" stroke-width="1.7"/></svg>';
      return;
    }
    if (index === scenes.length - 1) {
      nextLabel.textContent = "Fin del recorrido";
      nextButton.innerHTML = 'Reiniciar <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 10a8 8 0 1 1 2 6" fill="none" stroke="currentColor" stroke-width="1.7"/><path d="M4 4v6h6" fill="none" stroke="currentColor" stroke-width="1.7"/></svg>';
    } else {
      nextLabel.textContent = "Siguiente: " + labelFor(index + 1);
      nextButton.innerHTML = 'Siguiente <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 5 7 7-7 7" fill="none" stroke="currentColor" stroke-width="1.7"/></svg>';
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
      elapsed += now - previousFrame;
      previousFrame = now;
      updateProgress();
      if (elapsed >= durations[index]) {
        advance(1);
        return;
      }
      frameId = requestAnimationFrame(tick);
    };
    frameId = requestAnimationFrame(tick);
  }

  function show(nextIndex, options = {}) {
    const safeIndex = Math.max(0, Math.min(scenes.length - 1, nextIndex));
    index = safeIndex;
    started = started || options.started === true;
    elapsed = 0;
    scenes.forEach((scene, i) => {
      scene.classList.toggle("is-active", i === index);
      scene.setAttribute("aria-hidden", i === index ? "false" : "true");
    });
    chapters.forEach((chapter, i) => {
      const active = i === index;
      chapter.classList.toggle("is-active", active);
      chapter.setAttribute("aria-current", active ? "step" : "false");
    });
    updateMeta();
    updateProgress();
    setPlayingIcon();
    if (playing) startTimer();
    else stopTimer();
    if (options.focus) {
      scenes[index].querySelector("h1, h2")?.focus?.();
    }
  }

  function advance(direction) {
    if (index === scenes.length - 1 && direction > 0) {
      playing = false;
      setPlayingIcon();
      nextLabel.textContent = "Fin del recorrido";
      updateProgress();
      return;
    }
    show(index + direction, { started: true, focus: true });
  }

  function play() {
    if (index === scenes.length - 1) {
      show(0, { started: true });
    }
    playing = true;
    started = true;
    elapsed = 0;
    setPlayingIcon();
    updateMeta();
    startTimer();
  }

  function pause() {
    playing = false;
    stopTimer();
    setPlayingIcon();
    updateProgress();
  }

  function toggle() {
    if (playing) pause();
    else play();
  }

  document.addEventListener("click", (event) => {
    const action = event.target.closest("[data-action]")?.dataset.action;
    if (action === "start") {
      show(1, { started: true });
      play();
      return;
    }
    if (action === "next") {
      if (index === scenes.length - 1) {
        pause();
        show(0, { started: false });
        return;
      }
      const shouldResume = playing;
      pause();
      advance(1);
      if (shouldResume && index < scenes.length - 1) play();
      return;
    }
    if (action === "prev") {
      const shouldResume = playing;
      pause();
      advance(-1);
      if (shouldResume && index > 0) play();
      return;
    }
    if (action === "toggle") {
      toggle();
      return;
    }
    if (action === "fullscreen") {
      if (!document.fullscreenElement) {
        document.documentElement.requestFullscreen?.().catch(() => {});
      } else {
        document.exitFullscreen?.();
      }
    }
  });

  document.querySelectorAll("[data-go]").forEach((element) => {
    element.addEventListener("click", () => {
      const target = Number(element.dataset.go);
      pause();
      show(target, { started: target > 0, focus: true });
    });
  });

  document.addEventListener("keydown", (event) => {
    const tag = event.target.tagName;
    if (tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT") return;
    if (event.key === "ArrowRight" || event.key === "PageDown" || (event.key === " " && !event.shiftKey)) {
      event.preventDefault();
      if (event.key === " ") toggle();
      else {
        pause();
        advance(1);
      }
    } else if (event.key === "ArrowLeft" || event.key === "PageUp") {
      event.preventDefault();
      pause();
      advance(-1);
    } else if (event.key.toLowerCase() === "p") {
      event.preventDefault();
      toggle();
    }
  });

  show(0, { started: false });
})();
