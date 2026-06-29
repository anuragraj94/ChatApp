// ChatConnect group chat client
(function () {
  const app = document.getElementById("groupApp");
  const groupId = Number.parseInt(app.dataset.groupId, 10);
  const currentId = Number.parseInt(app.dataset.currentId, 10);
  const messagesEl = document.getElementById("messages");
  const msgForm = document.getElementById("msgForm");
  const msgInput = document.getElementById("msgInput");

  if ("Notification" in globalThis && Notification.permission === "default") {
    Notification.requestPermission();
  }

  function escapeHtml(s) {
    const div = document.createElement("div");
    div.textContent = s;
    return div.innerHTML;
  }

  function renderBody(msg, senderEmail) {
    const mine = msg.senderId === currentId;
    const sender =
      mine || !senderEmail
        ? ""
        : `<span class="sender">${escapeHtml(senderEmail)}</span>`;
    if (msg.isDeleted)
      return `${sender}<span class="fst-italic text-muted">🚫 Message deleted</span>`;
    const att = globalThis.ChatAttach?.body(msg);
    const inner = att || `<span class="text">${escapeHtml(msg.text)}</span>`;
    const time = new Date(msg.sentAt).toLocaleTimeString([], {
      hour: "2-digit",
      minute: "2-digit",
    });
    const edited = msg.isEdited ? `<span class="edited">(edited)</span>` : "";
    const actions = mine
      ? `<span class="msg-actions"><a href="#" class="edit-msg">✎</a><a href="#" class="del-msg">🗑</a></span>`
      : "";
    return `${sender}${inner}${edited}<span class="time">${time}</span>${actions}`;
  }

  function buildMsg(msg, senderEmail) {
    const mine = msg.senderId === currentId;
    const wrap = document.createElement("div");
    wrap.dataset.id = msg.id;
    wrap.className = "msg " + (mine ? "mine" : "theirs");
    wrap.innerHTML = `<div class="bubble">${renderBody(msg, senderEmail)}</div>`;
    return wrap;
  }

  function addMessage(msg, senderEmail) {
    messagesEl.appendChild(buildMsg(msg, senderEmail));
    messagesEl.scrollTop = messagesEl.scrollHeight;
  }

  function prependMessage(msg) {
    messagesEl.insertBefore(buildMsg(msg, null), messagesEl.firstChild);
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
      "Notification" in globalThis &&
      Notification.permission === "granted"
    ) {
      new Notification(senderEmail, { body: msg.text });
    }
  });

  connection.on("GroupMessageEdited", (msg) => {
    const w = document.querySelector(`[data-id='${msg.id}'] .bubble`);
    if (w) {
      const sender = w.querySelector(".sender")?.textContent;
      w.innerHTML = renderBody(msg, sender);
    }
  });

  connection.on("GroupMessageDeleted", (id) => {
    const w = document.querySelector(`[data-id='${id}'] .bubble`);
    if (w) {
      const sender = w.querySelector(".sender")?.outerHTML || "";
      w.innerHTML = `${sender}<span class="fst-italic text-muted">🚫 Message deleted</span>`;
    }
  });

  // Typing indicator
  const typingEl = document.getElementById("typingIndicator");
  const typers = new Set();
  connection.on("GroupTypingState", (gid, email, isTyping) => {
    if (gid !== groupId) return;
    if (isTyping) typers.add(email);
    else typers.delete(email);
    if (typers.size === 0) typingEl.classList.add("d-none");
    else {
      typingEl.textContent = [...typers].join(", ") + " typing…";
      typingEl.classList.remove("d-none");
    }
  });

  let typingTimer = null;
  msgInput.addEventListener("input", () => {
    connection.invoke("GroupTyping", groupId, true).catch(() => {});
    clearTimeout(typingTimer);
    typingTimer = setTimeout(
      () => connection.invoke("GroupTyping", groupId, false).catch(() => {}),
      1500,
    );
  });

  // Edit / delete
  messagesEl.addEventListener("click", (e) => {
    const wrap = e.target.closest(".msg");
    if (!wrap) return;
    const id = Number.parseInt(wrap.dataset.id, 10);
    if (e.target.classList.contains("edit-msg")) {
      e.preventDefault();
      const cur = wrap.querySelector(".text")?.textContent || "";
      const text = prompt("Edit message", cur);
      if (text?.trim())
        connection.invoke("EditGroupMessage", groupId, id, text.trim());
    } else if (e.target.classList.contains("del-msg")) {
      e.preventDefault();
      if (confirm("Delete this message?"))
        connection.invoke("DeleteGroupMessage", groupId, id);
    }
  });

  // Infinite scroll
  let loadingOlder = false;
  messagesEl.addEventListener("scroll", async () => {
    if (messagesEl.scrollTop > 0 || loadingOlder) return;
    const first = messagesEl.querySelector(".msg");
    if (!first) return;
    loadingOlder = true;
    try {
      const r = await fetch(
        `/Group/Older?id=${groupId}&beforeId=${first.dataset.id}`,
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
        const r = await globalThis.ChatAttach.upload(file, tokenEl.value);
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
