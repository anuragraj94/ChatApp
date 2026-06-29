// ChatConnect group chat client
(function () {
  const app = document.getElementById("groupApp");
  const groupId = parseInt(app.dataset.groupId, 10);
  const currentId = parseInt(app.dataset.currentId, 10);
  const messagesEl = document.getElementById("messages");
  const msgForm = document.getElementById("msgForm");
  const msgInput = document.getElementById("msgInput");

  if ("Notification" in window && Notification.permission === "default") {
    Notification.requestPermission();
  }

  function escapeHtml(s) {
    const div = document.createElement("div");
    div.textContent = s;
    return div.innerHTML;
  }

  function addMessage(msg, senderEmail) {
    const mine = msg.senderId === currentId;
    const time = new Date(msg.sentAt).toLocaleTimeString([], {
      hour: "2-digit",
      minute: "2-digit",
    });
    const wrap = document.createElement("div");
    wrap.className = "msg " + (mine ? "mine" : "theirs");
    const sender = mine
      ? ""
      : `<span class="sender">${escapeHtml(senderEmail)}</span>`;
    const att = window.ChatAttach && window.ChatAttach.body(msg);
    const inner = att || escapeHtml(msg.text);
    wrap.innerHTML = `<div class="bubble">${sender}${inner}<span class="time">${time}</span></div>`;
    messagesEl.appendChild(wrap);
    messagesEl.scrollTop = messagesEl.scrollHeight;
  }

  const connection = new signalR.HubConnectionBuilder()
    .withUrl("/chatHub")
    .withAutomaticReconnect()
    .build();

  connection.on("ReceiveGroupMessage", (msg, senderEmail) => {
    if (msg.groupId !== groupId) return;
    addMessage(msg, senderEmail);
    if (
      msg.senderId !== currentId &&
      document.hidden &&
      "Notification" in window &&
      Notification.permission === "granted"
    ) {
      new Notification(senderEmail, { body: msg.text });
    }
  });

  msgForm.addEventListener("submit", (e) => {
    e.preventDefault();
    const text = msgInput.value.trim();
    if (!text) return;
    connection.invoke("SendGroupMessage", groupId, text).catch(console.error);
    msgInput.value = "";
  });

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
          "SendGroupAttachment",
          groupId,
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
          "SendGroupAttachment",
          groupId,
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

  connection
    .start()
    .then(() => connection.invoke("JoinGroup", groupId))
    .catch(console.error);
})();
