// ChatConnect client: SignalR chat + WebRTC audio calling
(function () {
  const app = document.getElementById("chatApp");
  const currentId = Number.parseInt(app.dataset.currentId, 10);
  const otherId = Number.parseInt(app.dataset.otherId, 10);
  const otherEmail = app.dataset.otherEmail;

  const messagesEl = document.getElementById("messages");
  const msgForm = document.getElementById("msgForm");
  const msgInput = document.getElementById("msgInput");

  const incomingModal = new bootstrap.Modal(
    document.getElementById("incomingModal"),
  );
  const callModal = new bootstrap.Modal(document.getElementById("callModal"));
  const remoteAudio = document.getElementById("remoteAudio");

  let connection = new signalR.HubConnectionBuilder()
    .withUrl("/chatHub")
    .withAutomaticReconnect()
    .build();

  // ---------------- Chat ----------------
  if ("Notification" in globalThis && Notification.permission === "default") {
    Notification.requestPermission();
    document.addEventListener("click", () => Notification.requestPermission(), {
      once: true,
    });
  }

  function notify(title, body) {
    if ("Notification" in globalThis && Notification.permission === "granted") {
      new Notification(title, { body });
    } else {
      toast(title, body);
    }
  }

  function toast(title, body) {
    let host = document.getElementById("toastHost");
    if (!host) {
      host = document.createElement("div");
      host.id = "toastHost";
      document.body.appendChild(host);
    }
    const el = document.createElement("div");
    el.className = "app-toast";
    el.innerHTML = `<strong>${escapeHtml(title)}</strong><br>${escapeHtml(body || "")}`;
    host.appendChild(el);
    setTimeout(() => el.remove(), 4000);
  }

  function escapeHtml(s) {
    const div = document.createElement("div");
    div.textContent = s;
    return div.innerHTML;
  }

  let lastDay = "";
  function insertDateDivider(sentAt) {
    const d = new Date(sentAt);
    const key = d.toDateString();
    if (key === lastDay) return;
    lastDay = key;
    const today = new Date().toDateString();
    const yest = new Date(Date.now() - 86400000).toDateString();
    let label = d.toLocaleDateString();
    if (key === today) label = "Today";
    else if (key === yest) label = "Yesterday";
    const div = document.createElement("div");
    div.className = "date-divider";
    div.innerHTML = `<span>${label}</span>`;
    messagesEl.appendChild(div);
  }

  function addMessage(msg) {
    const mine = msg.senderId === currentId;
    const wrap = document.createElement("div");
    wrap.dataset.id = msg.id;
    const time = new Date(msg.sentAt).toLocaleTimeString([], {
      hour: "2-digit",
      minute: "2-digit",
    });
    insertDateDivider(msg.sentAt);
    if (msg.isSystem) {
      wrap.className = "msg system";
      wrap.innerHTML = `<div class="sys-chip">${escapeHtml(msg.text)} · ${time}</div>`;
    } else {
      wrap.className = "msg " + (mine ? "mine" : "theirs");
      wrap.innerHTML = `<div class="bubble">${renderBody(msg)}</div>`;
    }
    messagesEl.appendChild(wrap);
    messagesEl.scrollTop = messagesEl.scrollHeight;
    return wrap;
  }

  function renderBody(msg) {
    if (msg.isDeleted)
      return `<span class="fst-italic text-muted">🚫 Message deleted</span>`;
    const att = globalThis.ChatAttach?.body(msg);
    const inner =
      att ||
      `<span class="text">${globalThis.ChatAttach.linkify(msg.text)}</span>`;
    const mine = msg.senderId === currentId;
    const time = new Date(msg.sentAt).toLocaleTimeString([], {
      hour: "2-digit",
      minute: "2-digit",
    });
    const quote = msg.replyPreview
      ? `<div class="reply-quote">${escapeHtml(msg.replyPreview)}</div>`
      : "";
    const fwd = msg.isForwarded ? `<div class="fwd-tag">↪ Forwarded</div>` : "";
    const pin = msg.isPinned ? `<span class="pin-tag">📌</span>` : "";
    const edited = msg.isEdited ? `<span class="edited">(edited)</span>` : "";
    const readClass = msg.isRead ? " read" : "";
    const tickGlyph = msg.isRead || msg.isDelivered ? "✓✓" : "✓";
    const ticks = mine
      ? `<span class="ticks${readClass}">${tickGlyph}</span>`
      : "";
    const mineActions = mine
      ? `<a href="#" class="edit-msg">✎</a><a href="#" class="del-msg">🗑</a>`
      : "";
    const actions = `<span class="msg-actions"><a href="#" class="reply-msg">↩</a><a href="#" class="react-msg">😊</a><a href="#" class="fwd-msg">↪</a><a href="#" class="pin-msg">📌</a><a href="#" class="star-msg">⭐</a>${mineActions}</span>`;
    return `${pin}${fwd}${quote}${inner}${edited}<span class="time">${time}</span>${ticks}${actions}<div class="reactions"></div>`;
  }

  connection.on("ReceiveMessage", (msg) => {
    if (
      (msg.senderId === currentId && msg.receiverId === otherId) ||
      (msg.senderId === otherId && msg.receiverId === currentId)
    ) {
      addMessage(msg);
      if (msg.senderId === otherId) {
        if (document.hidden) notify(otherEmail, msg.text);
        connection.invoke("MarkRead", otherId).catch(console.error);
      }
    } else if (msg.receiverId === currentId) {
      notify("New message", msg.text);
      connection.invoke("MarkDelivered", msg.senderId).catch(() => {});
    }
  });

  connection.on("TypingState", (userId, isTyping) => {
    if (userId !== otherId) return;
    document
      .getElementById("typingIndicator")
      .classList.toggle("d-none", !isTyping);
  });

  connection.on("MessagesRead", (readerId, ids) => {
    if (readerId !== otherId) return;
    ids.forEach((id) => {
      const t = document.querySelector(`[data-id='${id}'] .ticks`);
      if (t) {
        t.textContent = "✓✓";
        t.classList.add("read");
      }
    });
  });

  connection.on("MessageEdited", (msg) => {
    const w = document.querySelector(`[data-id='${msg.id}'] .bubble`);
    if (w) w.innerHTML = renderBody(msg);
  });

  connection.on("MessageDeleted", (id) => {
    const w = document.querySelector(`[data-id='${id}'] .bubble`);
    if (w)
      w.innerHTML = `<span class="fst-italic text-muted">🚫 Message deleted</span>`;
  });

  connection.on("ReactionUpdated", (id, counts) => {
    const bar = document.querySelector(`[data-id='${id}'] .reactions`);
    if (!bar) return;
    bar.innerHTML = Object.entries(counts)
      .map(([e, n]) => `<span class="reaction">${e} ${n}</span>`)
      .join("");
  });

  connection.on("MessagesDelivered", (receiverId, ids) => {
    if (receiverId !== otherId) return;
    ids.forEach((id) => {
      const t = document.querySelector(`[data-id='${id}'] .ticks`);
      if (t && !t.classList.contains("read")) t.textContent = "✓✓";
    });
  });

  connection.on("MessagePinned", (id, pinned) => {
    const b = document.querySelector(`[data-id='${id}'] .bubble`);
    if (!b) return;
    let tag = b.querySelector(".pin-tag");
    if (pinned && !tag)
      b.insertAdjacentHTML("afterbegin", '<span class="pin-tag">📌</span>');
    else if (!pinned && tag) tag.remove();
  });

  connection.on("MessageStarred", (id, starred) => {
    const w = document.querySelector(`[data-id='${id}']`);
    if (w) w.classList.toggle("starred", starred);
  });

  // Reply state
  let replyTo = null;
  const replyBar = document.getElementById("replyBar");
  const replyText = document.getElementById("replyText");
  const cancelReply = document.getElementById("cancelReply");
  cancelReply?.addEventListener("click", () => {
    replyTo = null;
    replyBar.classList.add("d-none");
  });
  const EMOJIS = ["👍", "❤️", "😂", "😮", "😢", "🙏"];

  // Edit / delete / reply / react via delegation
  messagesEl.addEventListener("click", (e) => {
    const wrap = e.target.closest(".msg");
    if (!wrap) return;
    const id = Number.parseInt(wrap.dataset.id, 10);
    if (e.target.classList.contains("edit-msg")) {
      e.preventDefault();
      const cur = wrap.querySelector(".text")?.textContent || "";
      const text = prompt("Edit message", cur);
      if (text?.trim()) connection.invoke("EditMessage", id, text.trim());
    } else if (e.target.classList.contains("del-msg")) {
      e.preventDefault();
      if (confirm("Delete this message?"))
        connection.invoke("DeleteMessage", id);
    } else if (e.target.classList.contains("reply-msg")) {
      e.preventDefault();
      replyTo = id;
      replyText.textContent =
        wrap.querySelector(".text")?.textContent || "attachment";
      replyBar.classList.remove("d-none");
      msgInput.focus();
    } else if (e.target.classList.contains("react-msg")) {
      e.preventDefault();
      const emoji = prompt("React with: " + EMOJIS.join(" "), "👍");
      if (emoji?.trim()) connection.invoke("React", id, otherId, emoji.trim());
    } else if (e.target.classList.contains("fwd-msg")) {
      e.preventDefault();
      forwardId = id;
      bootstrap.Modal.getOrCreateInstance(
        document.getElementById("contactModal"),
      ).show();
    } else if (e.target.classList.contains("pin-msg")) {
      e.preventDefault();
      connection.invoke("PinMessage", id, otherId).catch(console.error);
    } else if (e.target.classList.contains("star-msg")) {
      e.preventDefault();
      connection.invoke("StarMessage", id).catch(console.error);
    }
  });
  let forwardId = null;

  // Typing indicator (outgoing)
  let typingTimer = null;
  msgInput.addEventListener("input", () => {
    connection.invoke("Typing", otherId, true).catch(() => {});
    clearTimeout(typingTimer);
    typingTimer = setTimeout(
      () => connection.invoke("Typing", otherId, false).catch(() => {}),
      1500,
    );
  });

  // Infinite scroll: load older messages
  let loadingOlder = false;
  messagesEl.addEventListener("scroll", async () => {
    if (messagesEl.scrollTop > 0 || loadingOlder) return;
    const first = messagesEl.querySelector(".msg");
    if (!first) return;
    loadingOlder = true;
    try {
      const r = await fetch(
        `/Chat/Older?id=${otherId}&beforeId=${first.dataset.id}`,
      );
      const older = await r.json();
      const prevHeight = messagesEl.scrollHeight;
      older.reverse().forEach((m) => prependMessage(m));
      messagesEl.scrollTop = messagesEl.scrollHeight - prevHeight;
    } catch (err) {
      console.error(err);
    }
    loadingOlder = false;
  });

  function prependMessage(msg) {
    const mine = msg.senderId === currentId;
    const wrap = document.createElement("div");
    wrap.dataset.id = msg.id;
    const side = mine ? "mine" : "theirs";
    wrap.className = msg.isSystem ? "msg system" : "msg " + side;
    wrap.innerHTML = msg.isSystem
      ? `<div class="sys-chip">${escapeHtml(msg.text)}</div>`
      : `<div class="bubble">${renderBody(msg)}</div>`;
    messagesEl.insertBefore(wrap, messagesEl.firstChild);
  }

  // Search
  const btnSearch = document.getElementById("btnSearch");
  const searchBar = document.getElementById("searchBar");
  const searchInput = document.getElementById("searchInput");
  if (btnSearch) {
    btnSearch.addEventListener("click", () => {
      searchBar.classList.toggle("d-none");
      if (!searchBar.classList.contains("d-none")) searchInput.focus();
    });
    searchInput.addEventListener("input", () => {
      const term = searchInput.value.trim().toLowerCase();
      messagesEl.querySelectorAll(".msg").forEach((m) => {
        const txt = (m.textContent || "").toLowerCase();
        m.classList.toggle("d-none", term !== "" && !txt.includes(term));
      });
    });
  }

  // Mark conversation read on open
  connection.onreconnected(() =>
    connection.invoke("MarkRead", otherId).catch(() => {}),
  );

  // Block / unblock
  const btnBlock = document.getElementById("btnBlock");
  btnBlock?.addEventListener("click", async () => {
    const r = await fetch("/Home/Block", {
      method: "POST",
      headers: { RequestVerificationToken: tokenEl.value },
      body: new URLSearchParams({ userId: otherId }),
    });
    const d = await r.json();
    btnBlock.textContent = d.blocked ? "Unblock" : "Block";
    msgInput.disabled = d.blocked;
  });

  msgForm.addEventListener("submit", (e) => {
    e.preventDefault();
    const text = msgInput.value.trim();
    if (!text) return;
    if (replyTo) {
      connection
        .invoke("SendReply", otherId, text, replyTo, replyText.textContent)
        .catch(console.error);
      replyTo = null;
      replyBar.classList.add("d-none");
    } else {
      connection.invoke("SendMessage", otherId, text).catch(console.error);
    }
    msgInput.value = "";
  });

  // ---- Emoji picker ----
  const btnEmoji = document.getElementById("btnEmoji");
  const palette = document.getElementById("emojiPalette");
  if (btnEmoji && palette) {
    const PICKS =
      "😀😁😂🤣😊😍😘😎🤔😴😢😭😡👍👎🙏👏🙌💪🔥🎉❤️💔⭐✅❌📎🎵☕🍕".match(
        /\p{Extended_Pictographic}\uFE0F?/gu,
      );
    palette.innerHTML = PICKS.map(
      (e) => `<button type="button" class="emoji-btn">${e}</button>`,
    ).join("");
    btnEmoji.addEventListener("click", () =>
      palette.classList.toggle("d-none"),
    );
    palette.addEventListener("click", (e) => {
      if (!e.target.classList.contains("emoji-btn")) return;
      msgInput.value += e.target.textContent;
      msgInput.focus();
    });
    document.addEventListener("click", (e) => {
      if (!palette.contains(e.target) && e.target !== btnEmoji)
        palette.classList.add("d-none");
    });
  }

  const fileInput = document.getElementById("fileInput");
  const btnDoc = document.getElementById("btnDoc");
  const tokenEl = document.querySelector(
    'input[name="__RequestVerificationToken"]',
  );
  if (btnDoc) btnDoc.addEventListener("click", () => fileInput.click());
  if (fileInput) {
    fileInput.addEventListener("change", async () => {
      const file = fileInput.files[0];
      if (!file) return;
      try {
        const r = await globalThis.ChatAttach.upload(file, tokenEl.value);
        await connection.invoke(
          "SendAttachment",
          otherId,
          r.type,
          r.name,
          r.url,
          r.name,
        );
      } catch (err) {
        alert(err.message || "Upload failed");
      }
      fileInput.value = "";
    });
  }
  document.querySelectorAll(".share-contact").forEach((b) => {
    b.addEventListener("click", () => {
      if (forwardId) {
        connection
          .invoke("ForwardMessage", forwardId, Number(b.dataset.id))
          .catch(console.error);
        forwardId = null;
      } else {
        connection
          .invoke(
            "SendAttachment",
            otherId,
            "contact",
            b.dataset.email,
            null,
            b.dataset.name,
          )
          .catch(console.error);
      }
      bootstrap.Modal.getInstance(
        document.getElementById("contactModal"),
      )?.hide();
    });
  });

  // ---- Drag-drop + paste upload ----
  async function sendFile(file) {
    if (!file) return;
    try {
      const r = await globalThis.ChatAttach.upload(file, tokenEl.value);
      await connection.invoke(
        "SendAttachment",
        otherId,
        r.type,
        r.name,
        r.url,
        r.name,
      );
    } catch (err) {
      alert(err.message || "Upload failed");
    }
  }
  ["dragover", "drop"].forEach((ev) =>
    messagesEl.addEventListener(ev, (e) => {
      e.preventDefault();
      messagesEl.classList.toggle("drag-over", ev === "dragover");
    }),
  );
  messagesEl.addEventListener("dragleave", () =>
    messagesEl.classList.remove("drag-over"),
  );
  messagesEl.addEventListener("drop", (e) => {
    if (e.dataTransfer.files.length) sendFile(e.dataTransfer.files[0]);
  });
  msgInput.addEventListener("paste", (e) => {
    const item = [...(e.clipboardData?.items || [])].find((i) =>
      i.type.startsWith("image/"),
    );
    if (item) sendFile(item.getAsFile());
  });

  // ---- Voice messages ----
  const btnMic = document.getElementById("btnMic");
  let recorder = null;
  let chunks = [];
  if (btnMic) {
    btnMic.addEventListener("click", async () => {
      if (recorder?.state === "recording") {
        recorder.stop();
        return;
      }
      try {
        const stream = await navigator.mediaDevices.getUserMedia({
          audio: true,
        });
        recorder = new MediaRecorder(stream);
        chunks = [];
        recorder.ondataavailable = (e) => chunks.push(e.data);
        recorder.onstop = () => {
          stream.getTracks().forEach((t) => t.stop());
          btnMic.classList.remove("recording");
          const blob = new Blob(chunks, { type: "audio/webm" });
          sendFile(new File([blob], "voice.webm", { type: "audio/webm" }));
        };
        recorder.start();
        btnMic.classList.add("recording");
      } catch {
        alert("Microphone unavailable.");
      }
    });
  }

  connection.on("PresenceUpdated", (userId, isOnline) => {
    if (userId !== otherId) return;
    const dot = document.getElementById("otherPresence");
    const status = document.getElementById("otherStatus");
    dot.classList.toggle("online", isOnline);
    dot.classList.toggle("offline", !isOnline);
    status.textContent = isOnline ? "Online" : "Offline";
  });

  // ---------------- WebRTC ----------------
  let peer = null;
  let localStream = null;
  let activeCallId = null;
  let peerUserId = null;
  let isVideo = false;
  let timerHandle = null;
  let muted = false;
  let videoOff = false;
  let callStartTime = null;

  const rtcConfig = { iceServers: [{ urls: "stun:stun.l.google.com:19302" }] };
  const remoteVideo = document.getElementById("remoteVideo");
  const localVideo = document.getElementById("localVideo");
  const videoArea = document.getElementById("videoArea");
  const btnVideoToggle = document.getElementById("btnVideoToggle");

  // ---- Ringtone (Web Audio, no files needed) ----
  let audioCtx = null;
  let ringTimer = null;
  function ring(beepMs, gapMs) {
    stopRing();
    audioCtx =
      audioCtx ||
      new (globalThis.AudioContext || globalThis.webkitAudioContext)();
    const play = () => {
      const osc = audioCtx.createOscillator();
      const gain = audioCtx.createGain();
      osc.frequency.value = 440;
      gain.gain.value = 0.15;
      osc.connect(gain).connect(audioCtx.destination);
      osc.start();
      osc.stop(audioCtx.currentTime + beepMs / 1000);
    };
    play();
    ringTimer = setInterval(play, beepMs + gapMs);
  }
  function stopRing() {
    if (ringTimer) {
      clearInterval(ringTimer);
      ringTimer = null;
    }
  }

  async function getMedia(video) {
    if (!localStream) {
      localStream = await navigator.mediaDevices.getUserMedia({
        audio: true,
        video: video,
      });
    }
    return localStream;
  }

  function showVideoUi() {
    videoArea.classList.toggle("d-none", !isVideo);
    btnVideoToggle.classList.toggle("d-none", !isVideo);
    if (isVideo && localStream) localVideo.srcObject = localStream;
  }

  function createPeer() {
    peer = new RTCPeerConnection(rtcConfig);
    peer.onicecandidate = (e) => {
      if (e.candidate) {
        connection
          .invoke("SendIceCandidate", peerUserId, JSON.stringify(e.candidate))
          .catch(console.error);
      }
    };
    peer.ontrack = (e) => {
      remoteVideo.srcObject = e.streams[0];
      remoteAudio.srcObject = e.streams[0];
    };
    localStream.getTracks().forEach((t) => peer.addTrack(t, localStream));
  }

  function startTimer() {
    let s = 0;
    const el = document.getElementById("callTimer");
    callStartTime = Date.now();
    timerHandle = setInterval(() => {
      s++;
      const m = String(Math.floor(s / 60)).padStart(2, "0");
      const sec = String(s % 60).padStart(2, "0");
      el.textContent = `${m}:${sec}`;
    }, 1000);
  }

  function callKind() {
    return isVideo ? "Video call" : "Voice call";
  }

  function logCall(text) {
    if (peerUserId == null) return;
    connection.invoke("LogCall", peerUserId, text).catch(console.error);
  }

  function cleanupCall() {
    stopRing();
    if (timerHandle) {
      clearInterval(timerHandle);
      timerHandle = null;
    }
    if (peer) {
      peer.close();
      peer = null;
    }
    if (localStream) {
      localStream.getTracks().forEach((t) => t.stop());
      localStream = null;
    }
    activeCallId = null;
    peerUserId = null;
    muted = false;
    isVideo = false;
    videoOff = false;
    document.getElementById("callTimer").textContent = "00:00";
    document.getElementById("btnMute").textContent = "Mute";
    btnVideoToggle.textContent = "Stop Video";
    videoArea.classList.add("d-none");
    btnVideoToggle.classList.add("d-none");
    remoteVideo.srcObject = null;
    localVideo.srcObject = null;
    callModal.hide();
  }

  // Outgoing call
  async function startOutgoing(video) {
    try {
      isVideo = video;
      await getMedia(video);
      peerUserId = otherId;
      document.getElementById("callPeer").textContent = otherEmail;
      document.getElementById("callState").textContent = "Ringing...";
      showVideoUi();
      callModal.show();
      await connection.invoke("StartCall", otherId, video);
      ring(1000, 2000);
    } catch (err) {
      console.error(err);
      alert(
        video
          ? "Camera and microphone access are required."
          : "Microphone access is required to call.",
      );
      cleanupCall();
    }
  }

  document
    .getElementById("btnCall")
    .addEventListener("click", () => startOutgoing(false));
  document
    .getElementById("btnVideoCall")
    .addEventListener("click", () => startOutgoing(true));

  connection.on("IncomingCall", (callId, callerId, callerEmail, video) => {
    activeCallId = callId;
    peerUserId = callerId;
    isVideo = video;
    document.getElementById("incomingFrom").textContent =
      callerEmail + (video ? " (video call)" : "");
    incomingModal.show();
    ring(700, 600);
  });

  document.getElementById("btnAccept").addEventListener("click", async () => {
    incomingModal.hide();
    stopRing();
    try {
      await getMedia(isVideo);
      createPeer();
      document.getElementById("callPeer").textContent = otherEmail;
      document.getElementById("callState").textContent = "Connecting...";
      showVideoUi();
      callModal.show();
      await connection.invoke("AcceptCall", activeCallId, peerUserId);
    } catch (err) {
      console.error(err);
      cleanupCall();
    }
  });

  document.getElementById("btnReject").addEventListener("click", () => {
    incomingModal.hide();
    logCall(callKind() + " declined");
    connection
      .invoke("RejectCall", activeCallId, peerUserId)
      .catch(console.error);
    cleanupCall();
  });

  // Caller learns call accepted -> create offer
  connection.on("CallAccepted", async (callId) => {
    stopRing();
    activeCallId = callId;
    createPeer();
    const offer = await peer.createOffer();
    await peer.setLocalDescription(offer);
    await connection.invoke("SendOffer", peerUserId, JSON.stringify(offer));
    document.getElementById("callState").textContent = "Connecting...";
  });

  connection.on("CallRejected", () => {
    document.getElementById("callState").textContent = "Call rejected";
    cleanupCall();
  });

  connection.on("CallEnded", () => {
    cleanupCall();
  });

  connection.on("ReceiveOffer", async (fromId, offer) => {
    if (!peer) createPeer();
    await peer.setRemoteDescription(JSON.parse(offer));
    const answer = await peer.createAnswer();
    await peer.setLocalDescription(answer);
    await connection.invoke("SendAnswer", fromId, JSON.stringify(answer));
    document.getElementById("callState").textContent = "Connected";
    startTimer();
  });

  connection.on("ReceiveAnswer", async (fromId, answer) => {
    await peer.setRemoteDescription(JSON.parse(answer));
    document.getElementById("callState").textContent = "Connected";
    startTimer();
  });

  connection.on("ReceiveIceCandidate", async (fromId, candidate) => {
    try {
      await peer.addIceCandidate(JSON.parse(candidate));
    } catch (e) {
      console.error(e);
    }
  });

  document.getElementById("btnMute").addEventListener("click", () => {
    if (!localStream) return;
    muted = !muted;
    localStream.getAudioTracks().forEach((t) => (t.enabled = !muted));
    document.getElementById("btnMute").textContent = muted ? "Unmute" : "Mute";
  });

  btnVideoToggle.addEventListener("click", () => {
    if (!localStream) return;
    videoOff = !videoOff;
    localStream.getVideoTracks().forEach((t) => (t.enabled = !videoOff));
    btnVideoToggle.textContent = videoOff ? "Start Video" : "Stop Video";
  });

  document.getElementById("btnHangup").addEventListener("click", () => {
    if (activeCallId !== null && peerUserId !== null) {
      if (callStartTime) {
        const s = Math.floor((Date.now() - callStartTime) / 1000);
        const m = String(Math.floor(s / 60)).padStart(2, "0");
        const sec = String(s % 60).padStart(2, "0");
        logCall(`${callKind()} \u00b7 ${m}:${sec}`);
      } else {
        logCall(callKind() + " \u2014 no answer");
      }
      connection
        .invoke("HangUp", activeCallId, peerUserId)
        .catch(console.error);
    }
    cleanupCall();
  });

  connection
    .start()
    .then(() => connection.invoke("MarkRead", otherId).catch(() => {}))
    .catch(console.error);
})();
