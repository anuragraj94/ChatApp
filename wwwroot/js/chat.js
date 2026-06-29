// ChatConnect client: SignalR chat + WebRTC audio calling
(function () {
  const app = document.getElementById("chatApp");
  const currentId = parseInt(app.dataset.currentId, 10);
  const otherId = parseInt(app.dataset.otherId, 10);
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
  if ("Notification" in window && Notification.permission === "default") {
    Notification.requestPermission();
  }

  function notify(title, body) {
    if ("Notification" in window && Notification.permission === "granted") {
      new Notification(title, { body });
    }
  }

  function escapeHtml(s) {
    const div = document.createElement("div");
    div.textContent = s;
    return div.innerHTML;
  }

  function addMessage(msg) {
    const mine = msg.senderId === currentId;
    const wrap = document.createElement("div");
    const time = new Date(msg.sentAt).toLocaleTimeString([], {
      hour: "2-digit",
      minute: "2-digit",
    });
    if (msg.isSystem) {
      wrap.className = "msg system";
      wrap.innerHTML = `<div class="sys-chip">${escapeHtml(msg.text)} · ${time}</div>`;
    } else {
      wrap.className = "msg " + (mine ? "mine" : "theirs");
      const att = window.ChatAttach && window.ChatAttach.body(msg);
      const inner = att || escapeHtml(msg.text);
      wrap.innerHTML = `<div class="bubble">${inner}<span class="time">${time}</span></div>`;
    }
    messagesEl.appendChild(wrap);
    messagesEl.scrollTop = messagesEl.scrollHeight;
  }

  connection.on("ReceiveMessage", (msg) => {
    if (
      (msg.senderId === currentId && msg.receiverId === otherId) ||
      (msg.senderId === otherId && msg.receiverId === currentId)
    ) {
      addMessage(msg);
      if (msg.senderId === otherId && document.hidden) {
        notify(otherEmail, msg.text);
      }
    } else if (msg.receiverId === currentId) {
      notify("New message", msg.text);
    }
  });

  msgForm.addEventListener("submit", (e) => {
    e.preventDefault();
    const text = msgInput.value.trim();
    if (!text) return;
    connection.invoke("SendMessage", otherId, text).catch(console.error);
    msgInput.value = "";
  });

  // ---- Attachments ----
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
        const r = await window.ChatAttach.upload(file, tokenEl.value);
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
      bootstrap.Modal.getInstance(
        document.getElementById("contactModal"),
      )?.hide();
    });
  });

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
  let isCaller = false;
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
      audioCtx || new (window.AudioContext || window.webkitAudioContext)();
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
    isCaller = false;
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
      isCaller = true;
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
    isCaller = false;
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

  connection.start().catch(console.error);
})();
