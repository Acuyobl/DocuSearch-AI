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
  const muteButton = document.querySelector('[data-action="mute"]');
  const subtitle = document.getElementById("subtitle");
  const labels = chapters.map((chapter) => chapter.querySelector(".chapter-label").textContent.trim());
  const durations = scenes.map((scene) => Number(scene.dataset.duration) || 11000);

  const narration = [
    "Bienvenidos. Este recorrido muestra cómo la información de la empresa se convierte en respuestas claras, con fuentes y control.",
    "Cada día, la empresa genera contratos, informes, políticas y actas. La información existe, pero encontrarla depende de las carpetas, del correo y de la memoria de las personas.",
    "La solución cambia la pregunta. La empresa escribe lo que necesita saber y el sistema busca en los expedientes autorizados. Una respuesta clara, con la fuente exacta, en segundos.",
    "Primero entiende la pregunta. Después recupera los fragmentos relevantes, los ordena y redacta una respuesta. Finalmente, las reglas de la empresa verifican cada cita antes de mostrarla.",
    "El trabajo lo hace un equipo de siete agentes. El Recuperador encuentra la evidencia. El Redactor la convierte en una explicación. El Verificador controla las fuentes. Los demás agentes cuidan la carga, la calidad, la auditoría y la operación.",
    "La confianza no se pide: se demuestra. Cada afirmación importante llega con su documento y su página. Y si no hay información suficiente, el sistema lo dice en lugar de inventar.",
    "Antes, responder una pregunta podía significar revisar carpetas, correos y versiones distintas. Ahora la empresa hace una pregunta y recibe una respuesta con la fuente exacta, sin salir de un mismo lugar.",
    "Todo esto se apoya en herramientas que ya están funcionando: carga de PDF, búsqueda híbrida, agentes, conectores, permisos, auditoría, control del coste de IA y calidad del índice.",
    "La adopción puede ser gradual. Primero se cargan los expedientes clave. Después se prueba con un área y se ajustan permisos. Finalmente, la solución se amplía al resto de la empresa.",
    "La comodidad no puede costar control. La solución aplica permisos por rol, registra la actividad y permite que las acciones sensibles requieran una segunda aprobación.",
    "El resultado es simple: menos tiempo buscando, más tiempo decidiendo. La solución pone la memoria documental de la empresa al servicio de las personas que deciden."
  ];
  const audioFiles = [
    "assets/audio/00-inicio.mp3",
    "assets/audio/01-problema.mp3",
    "assets/audio/02-respuesta.mp3",
    "assets/audio/03-como-responde.mp3",
    "assets/audio/04-agentes.mp3",
    "assets/audio/05-fuentes.mp3",
    "assets/audio/06-dia-a-dia.mp3",
    "assets/audio/07-herramientas.mp3",
    "assets/audio/08-implantacion.mp3",
    "assets/audio/09-control.mp3",
    "assets/audio/10-cierre.mp3"
  ];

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

  const playIcon = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="m8 5 11 7-11 7z" fill="currentColor"/></svg>';
  const pauseIcon = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M8 5h3v14H8zM14 5h3v14h-3z" fill="currentColor"/></svg>';

  function labelFor(value) {
    return labels[value] || "Recorrido";
  }

  function updateProgress() {
    const audioDuration = Number.isFinite(audio.duration) ? audio.duration : 0;
    const ratio = audioReady && audioDuration > 0
      ? Math.min(1, audio.currentTime / audioDuration)
      : playing
        ? Math.min(1, elapsed / (durations[index] || 1))
        : 0;
    const percent = Math.round(ratio * 100);
    progressFill.style.width = percent + "%";
    progressBar.setAttribute("aria-valuenow", String(percent));
  }

  function showCaption() {
    const text = narration[index] || "";
    subtitle.textContent = text;
    subtitle.classList.toggle("is-visible", Boolean(text));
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

  function pauseAudio() {
    audio.pause();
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
    showCaption();
    updateMeta();
    updateProgress();
    setPlayingIcon();
    if (playing) {
      playAudio();
      startTimer();
    } else {
      pauseAudio();
      stopTimer();
    }
    if (options.focus) {
      scenes[index].querySelector("h1, h2")?.focus?.();
    }
  }

  function finish() {
    playing = false;
    stopTimer();
    pauseAudio();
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
    pauseAudio();
    setPlayingIcon();
    updateProgress();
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
  audio.addEventListener("timeupdate", () => {
    if (playing) updateProgress();
  });
  audio.addEventListener("error", () => {
    audioReady = false;
    if (playing) startTimer();
  });

  document.addEventListener("click", (event) => {
    const action = event.target.closest("[data-action]")?.dataset.action;
    if (action === "start") {
      show(0, { started: true, focus: true });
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
      if (shouldResume) play();
      return;
    }
    if (action === "prev") {
      const shouldResume = playing;
      pause();
      advance(-1);
      if (shouldResume) play();
      return;
    }
    if (action === "toggle") {
      toggle();
      return;
    }
    if (action === "replay") {
      replay();
      return;
    }
    if (action === "mute") {
      toggleMute();
      return;
    }
    if (action === "fullscreen") {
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
