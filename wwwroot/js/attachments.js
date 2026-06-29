// Shared rendering + upload helpers for chat attachments
globalThis.ChatAttach = (function () {
  function esc(s) {
    const d = document.createElement("div");
    d.textContent = s ?? "";
    return d.innerHTML;
  }

  // Returns inner bubble HTML for an attachment message; null for plain text
  function body(msg) {
    if (msg.messageType === "image" && msg.attachmentUrl) {
      return `<a href="${esc(msg.attachmentUrl)}" target="_blank"><img src="${esc(msg.attachmentUrl)}" class="att-img" alt=""></a>`;
    }
    if (msg.messageType === "voice" && msg.attachmentUrl) {
      return `<audio controls preload="none" class="att-voice" src="${esc(msg.attachmentUrl)}"></audio>`;
    }
    if (msg.messageType === "file" && msg.attachmentUrl) {
      return `<a href="${esc(msg.attachmentUrl)}" target="_blank" class="att-file">📄 ${esc(msg.attachmentName || "Document")}</a>`;
    }
    if (msg.messageType === "contact") {
      return `<div class="att-contact">👤 <strong>${esc(msg.attachmentName || "Contact")}</strong><br><small>${esc(msg.text)}</small></div>`;
    }
    return null;
  }

  // Escape then turn URLs into links
  function linkify(text) {
    return esc(text).replace(
      /(https?:\/\/[^\s<]+)/g,
      '<a href="$1" target="_blank" rel="noopener">$1</a>',
    );
  }

  async function upload(file, token) {
    const fd = new FormData();
    fd.append("file", file);
    const res = await fetch("/File/Upload", {
      method: "POST",
      headers: { RequestVerificationToken: token },
      body: fd,
    });
    if (!res.ok) {
      const e = await res.json().catch(() => ({}));
      throw new Error(e.error || "Upload failed");
    }
    return res.json();
  }

  return { body, upload, esc, linkify };
})();
