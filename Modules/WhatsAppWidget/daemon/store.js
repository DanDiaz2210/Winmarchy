import crypto from 'node:crypto';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const SAFE_FILENAME_RE = /^[a-zA-Z0-9._-]+$/;

const MIME_TO_EXT = {
  'image/jpeg': '.jpg',
  'image/jpg': '.jpg',
  'image/png': '.png',
  'image/webp': '.webp',
  'image/gif': '.gif',
  'audio/ogg': '.ogg',
  'audio/mpeg': '.mp3',
  'audio/mp4': '.m4a',
  'audio/aac': '.aac',
  'audio/wav': '.wav',
  'video/mp4': '.mp4'
};

export function resolveRuntimeDir(env = process.env) {
  if (env.WHATSAPP_RUNTIME_DIR && env.WHATSAPP_RUNTIME_DIR.trim()) {
    return env.WHATSAPP_RUNTIME_DIR.trim();
  }
  const base = env.LOCALAPPDATA || env.APPDATA || os.tmpdir();
  return path.join(base, 'whatsapp-widget-win');
}

function toUnixMs(rawTs) {
  if (rawTs == null) return Date.now();
  let num;
  if (typeof rawTs === 'object' && typeof rawTs.toNumber === 'function') {
    num = rawTs.toNumber();
  } else {
    num = Number(rawTs);
  }
  if (!Number.isFinite(num) || num <= 0) return Date.now();
  return num < 1e12 ? num * 1000 : num;
}

function unwrapMessageContent(message) {
  let current = message;
  for (let depth = 0; depth < 6 && current && typeof current === 'object'; depth += 1) {
    if (current.ephemeralMessage?.message) {
      current = current.ephemeralMessage.message;
    } else if (current.viewOnceMessage?.message) {
      current = current.viewOnceMessage.message;
    } else if (current.viewOnceMessageV2?.message) {
      current = current.viewOnceMessageV2.message;
    } else if (current.viewOnceMessageV2Extension?.message) {
      current = current.viewOnceMessageV2Extension.message;
    } else if (current.documentWithCaptionMessage?.message) {
      current = current.documentWithCaptionMessage.message;
    } else {
      break;
    }
  }
  return current;
}

function toBase64IfBinary(val) {
  if (!val) return null;
  if (typeof val === 'string') return val;
  if (Buffer.isBuffer(val)) return val.toString('base64');
  if (val instanceof Uint8Array) return Buffer.from(val).toString('base64');
  return null;
}

function buildMediaRef(kind, mediaObj) {
  if (!mediaObj || typeof mediaObj !== 'object') return null;
  const mediaKey = toBase64IfBinary(mediaObj.mediaKey);
  if (!mediaKey && !mediaObj.url && !mediaObj.directPath) return null;
  return {
    kind,
    url: mediaObj.url || null,
    directPath: mediaObj.directPath || null,
    mediaKey,
    fileSha256: toBase64IfBinary(mediaObj.fileSha256),
    fileEncSha256: toBase64IfBinary(mediaObj.fileEncSha256),
    fileLength: mediaObj.fileLength ? Number(mediaObj.fileLength) : null,
    mimetype: mediaObj.mimetype || null
  };
}

export function extractMessageInfo(waMsg) {
  if (!waMsg || !waMsg.key) return null;
  const jid = waMsg.key.remoteJid;
  const id = waMsg.key.id;
  if (!jid || !id || jid === 'status@broadcast' || jid.endsWith('@broadcast')) {
    return null;
  }

  const content = unwrapMessageContent(waMsg.message);
  if (!content || typeof content !== 'object') return null;

  let type = null;
  let text = '';
  let mimetype = null;
  let hasMedia = false;
  let ptt = false;
  let seconds = 0;
  let thumbnail = null;
  let mediaRef = null;

  if (typeof content.conversation === 'string') {
    type = 'text';
    text = content.conversation;
  } else if (content.extendedTextMessage?.text) {
    type = 'text';
    text = content.extendedTextMessage.text;
  } else if (content.imageMessage) {
    type = 'image';
    text = content.imageMessage.caption || '';
    mimetype = content.imageMessage.mimetype || 'image/jpeg';
    hasMedia = true;
    thumbnail = toBase64IfBinary(content.imageMessage.jpegThumbnail);
    mediaRef = buildMediaRef('imageMessage', content.imageMessage);
  } else if (content.audioMessage) {
    type = 'audio';
    mimetype = content.audioMessage.mimetype || 'audio/ogg; codecs=opus';
    ptt = Boolean(content.audioMessage.ptt);
    seconds = Number(content.audioMessage.seconds || 0);
    hasMedia = true;
    mediaRef = buildMediaRef('audioMessage', content.audioMessage);
  } else if (content.stickerMessage) {
    type = 'sticker';
    mimetype = content.stickerMessage.mimetype || 'image/webp';
    hasMedia = true;
    mediaRef = buildMediaRef('stickerMessage', content.stickerMessage);
  } else if (content.videoMessage) {
    type = 'video';
    text = content.videoMessage.caption || '';
    mimetype = content.videoMessage.mimetype || 'video/mp4';
    hasMedia = true;
    thumbnail = toBase64IfBinary(content.videoMessage.jpegThumbnail);
    mediaRef = buildMediaRef('videoMessage', content.videoMessage);
  } else if (content.documentMessage) {
    type = 'document';
    text = content.documentMessage.caption || content.documentMessage.fileName || '[Document]';
    mimetype = content.documentMessage.mimetype || 'application/octet-stream';
    hasMedia = true;
    mediaRef = buildMediaRef('documentMessage', content.documentMessage);
  } else if (content.reactionMessage) {
    return null;
  } else {
    return null;
  }

  const contextInfo =
    content.extendedTextMessage?.contextInfo ||
    content.imageMessage?.contextInfo ||
    content.videoMessage?.contextInfo ||
    content.audioMessage?.contextInfo ||
    content.documentMessage?.contextInfo ||
    content.stickerMessage?.contextInfo ||
    null;

  let quoted = null;
  if (contextInfo && contextInfo.stanzaId && contextInfo.quotedMessage) {
    const qContent = unwrapMessageContent(contextInfo.quotedMessage);
    let qText = '';
    if (typeof qContent?.conversation === 'string') qText = qContent.conversation;
    else if (qContent?.extendedTextMessage?.text) qText = qContent.extendedTextMessage.text;
    else if (qContent?.imageMessage) qText = qContent.imageMessage.caption || '[Imagen]';
    else if (qContent?.videoMessage) qText = qContent.videoMessage.caption || '[Video]';
    else if (qContent?.audioMessage) qText = qContent.audioMessage.ptt ? '[Nota de voz]' : '[Audio]';
    else if (qContent?.documentMessage) qText = qContent.documentMessage.fileName || '[Documento]';
    else if (qContent?.stickerMessage) qText = '[Sticker]';
    quoted = {
      id: contextInfo.stanzaId,
      participant: contextInfo.participant || null,
      text: qText
    };
  }

  return {
    id,
    jid,
    fromMe: Boolean(waMsg.key.fromMe),
    participant: waMsg.key.participant || null,
    pushName: waMsg.pushName || null,
    timestamp: toUnixMs(waMsg.messageTimestamp),
    type,
    text,
    mimetype,
    hasMedia,
    ptt,
    seconds,
    thumbnail,
    mediaRef,
    media: null,
    quoted
  };
}

function previewForMessage(msg) {
  if (msg.text && msg.text.trim()) {
    return msg.type === 'image' ? `[Image] ${msg.text.trim()}` : msg.text.trim();
  }
  switch (msg.type) {
    case 'image':
      return '[Image]';
    case 'audio':
      return msg.ptt ? '[Voice note]' : '[Audio]';
    case 'sticker':
      return '[Sticker]';
    case 'video':
      return '[Video]';
    case 'document':
      return '[Document]';
    default:
      return '';
  }
}

function extensionFromMime(mimetype) {
  if (!mimetype) return '.bin';
  const clean = String(mimetype).split(';')[0].trim().toLowerCase();
  return MIME_TO_EXT[clean] || '.bin';
}

export function createStore({ runtimeDir = resolveRuntimeDir(), maxMessagesPerChat = 100 } = {}) {
  const authDir = path.join(runtimeDir, 'auth');
  const mediaDir = path.join(runtimeDir, 'media');
  const avatarsDir = path.join(runtimeDir, 'avatars');
  const storePath = path.join(runtimeDir, 'store.json');
  const qrPath = path.join(runtimeDir, 'qr.png');

  fs.mkdirSync(runtimeDir, { recursive: true });
  fs.mkdirSync(authDir, { recursive: true });
  fs.mkdirSync(mediaDir, { recursive: true });
  fs.mkdirSync(avatarsDir, { recursive: true });

  const state = {
    contacts: {},
    chats: {},
    messages: {},
    lidMap: {},
    avatars: {}
  };

  if (fs.existsSync(storePath)) {
    try {
      const parsed = JSON.parse(fs.readFileSync(storePath, 'utf8'));
      if (parsed && typeof parsed === 'object') {
        if (parsed.contacts && typeof parsed.contacts === 'object') state.contacts = parsed.contacts;
        if (parsed.chats && typeof parsed.chats === 'object') state.chats = parsed.chats;
        if (parsed.messages && typeof parsed.messages === 'object') state.messages = parsed.messages;
        if (parsed.lidMap && typeof parsed.lidMap === 'object') state.lidMap = parsed.lidMap;
        if (parsed.avatars && typeof parsed.avatars === 'object') state.avatars = parsed.avatars;
      }
      for (const chat of Object.values(state.chats)) {
        if (chat && chat.lastMessageFromMe && chat.unreadCount > 0) {
          chat.unreadCount = 0;
        }
      }
    } catch {
      // Corrupt store file is ignored so the daemon starts cleanly
    }
  }

  let saveTimer = null;

  function flush() {
    if (saveTimer) {
      clearTimeout(saveTimer);
      saveTimer = null;
    }
    const tmpPath = `${storePath}.tmp`;
    fs.writeFileSync(tmpPath, JSON.stringify(state), 'utf8');
    fs.renameSync(tmpPath, storePath);
  }

  function scheduleSave() {
    if (saveTimer) return;
    saveTimer = setTimeout(() => {
      saveTimer = null;
      try {
        flush();
      } catch {
        // Non-fatal background flush failure
      }
    }, 350);
    saveTimer.unref?.();
  }

  function linkLid(lidJid, pnJid) {
    if (!lidJid || !pnJid || lidJid === pnJid) return false;
    const stripped = String(pnJid).replace(/:\d+(@|$)/, '$1');
    const normPn = stripped.includes('@') ? stripped : `${stripped.replace(/[^\d]/g, '')}@s.whatsapp.net`;
    if (!normPn || normPn.startsWith('@')) return false;
    let changed = false;
    if (state.lidMap[lidJid] !== normPn) {
      state.lidMap[lidJid] = normPn;
      changed = true;
    }
    if (state.lidMap[normPn] !== lidJid) {
      state.lidMap[normPn] = lidJid;
      changed = true;
    }
    return changed;
  }

  function upsertContacts(list = []) {
    let changed = false;
    for (const c of list) {
      if (!c || !c.id) continue;
      const prev = state.contacts[c.id] || { id: c.id };
      const merged = {
        id: c.id,
        name: c.name || prev.name || null,
        notify: c.notify || prev.notify || null,
        verifiedName: c.verifiedName || prev.verifiedName || null,
        lid: c.lid || prev.lid || null,
        phoneNumber: c.phoneNumber || prev.phoneNumber || null
      };
      state.contacts[c.id] = merged;

      if (merged.lid) {
        if (linkLid(merged.lid, c.id)) changed = true;
        const prevLid = state.contacts[merged.lid] || { id: merged.lid };
        state.contacts[merged.lid] = {
          ...prevLid,
          name: merged.name || prevLid.name || null,
          notify: merged.notify || prevLid.notify || null,
          verifiedName: merged.verifiedName || prevLid.verifiedName || null
        };
      }
      if (c.id.endsWith('@lid') && merged.phoneNumber) {
        if (linkLid(c.id, merged.phoneNumber)) changed = true;
      }
      changed = true;
    }
    if (changed) scheduleSave();
  }

  function upsertChats(list = []) {
    let changed = false;
    for (const chat of list) {
      if (!chat || !chat.id || chat.id === 'status@broadcast' || chat.id.endsWith('@broadcast')) {
        continue;
      }
      const prev = state.chats[chat.id] || {
        id: chat.id,
        name: null,
        unreadCount: 0,
        lastMessageTs: 0,
        lastMessageText: '',
        lastMessageType: null,
        lastMessageFromMe: false
      };
      const ts = chat.conversationTimestamp ? toUnixMs(chat.conversationTimestamp) : prev.lastMessageTs;
      const nextUnread = typeof chat.unreadCount === 'number' && chat.unreadCount >= 0
        ? chat.unreadCount
        : prev.unreadCount;
      state.chats[chat.id] = {
        ...prev,
        name: chat.name || chat.subject || prev.name,
        unreadCount: nextUnread,
        lastMessageTs: Math.max(prev.lastMessageTs || 0, ts || 0)
      };

      // Propagate unreadCount updates (e.g. read from phone/WhatsApp Web) across linked LID/PN JIDs
      if (typeof chat.unreadCount === 'number' && chat.unreadCount >= 0 && state.lidMap) {
        const linked = state.lidMap[chat.id];
        if (linked && state.chats[linked]) {
          state.chats[linked] = { ...state.chats[linked], unreadCount: nextUnread };
        }
        for (const [lidKey, pnVal] of Object.entries(state.lidMap)) {
          if (pnVal === chat.id && state.chats[lidKey]) {
            state.chats[lidKey] = { ...state.chats[lidKey], unreadCount: nextUnread };
          }
        }
      }
      changed = true;
    }
    if (changed) scheduleSave();
  }

  function upsertMessage(waMsg, { incrementUnread = false } = {}) {
    const normalized = extractMessageInfo(waMsg);
    if (!normalized) return null;

    const { jid } = normalized;
    const list = state.messages[jid] || (state.messages[jid] = []);
    const existingIdx = list.findIndex((m) => m.id === normalized.id);
    if (existingIdx >= 0) {
      const existing = list[existingIdx];
      list[existingIdx] = {
        ...existing,
        ...normalized,
        media: existing.media || normalized.media
      };
    } else {
      list.push(normalized);
      list.sort((a, b) => a.timestamp - b.timestamp);
      if (list.length > maxMessagesPerChat) {
        list.splice(0, list.length - maxMessagesPerChat);
      }
    }

    if (waMsg?.key?.remoteJid && waMsg?.key?.remoteJidAlt) {
      if (waMsg.key.remoteJid.endsWith('@lid')) {
        linkLid(waMsg.key.remoteJid, waMsg.key.remoteJidAlt);
      } else if (waMsg.key.remoteJidAlt.endsWith('@lid')) {
        linkLid(waMsg.key.remoteJidAlt, waMsg.key.remoteJid);
      }
    }

    if (!normalized.fromMe && normalized.pushName && !jid.endsWith('@g.us')) {
      upsertContacts([{ id: jid, notify: normalized.pushName }]);
    }

    const prevChat = state.chats[jid] || {
      id: jid,
      name: null,
      unreadCount: 0,
      lastMessageTs: 0,
      lastMessageText: '',
      lastMessageType: null,
      lastMessageFromMe: false
    };

    const isNewer = normalized.timestamp >= (prevChat.lastMessageTs || 0);
    const shouldInc = incrementUnread && !normalized.fromMe && existingIdx < 0;
    const nextUnread = (incrementUnread && normalized.fromMe)
      ? 0
      : (shouldInc ? (prevChat.unreadCount || 0) + 1 : (prevChat.unreadCount || 0));

    state.chats[jid] = {
      ...prevChat,
      name: prevChat.name || (!normalized.fromMe && !jid.endsWith('@g.us') ? normalized.pushName : null),
      unreadCount: nextUnread,
      lastMessageTs: isNewer ? normalized.timestamp : prevChat.lastMessageTs,
      lastMessageText: isNewer ? previewForMessage(normalized) : prevChat.lastMessageText,
      lastMessageType: isNewer ? normalized.type : prevChat.lastMessageType,
      lastMessageFromMe: isNewer ? normalized.fromMe : prevChat.lastMessageFromMe
    };

    scheduleSave();
    return list.find((m) => m.id === normalized.id) || normalized;
  }

  function saveMediaFile(msgId, buffer, mimetype) {
    if (!Buffer.isBuffer(buffer) || buffer.length === 0) {
      throw new Error('Media buffer must be non-empty');
    }
    const safeId = String(msgId || 'media').replace(/[^a-zA-Z0-9_-]/g, '').slice(0, 48) || 'media';
    const hash = crypto.createHash('sha1').update(buffer).digest('hex').slice(0, 8);
    const ext = extensionFromMime(mimetype);
    const filename = `${safeId}_${hash}${ext}`;
    const filePath = path.join(mediaDir, filename);
    const tmpPath = `${filePath}.tmp`;
    fs.writeFileSync(tmpPath, buffer);
    fs.renameSync(tmpPath, filePath);
    return {
      filename,
      mimetype: String(mimetype || 'application/octet-stream').split(';')[0].trim(),
      size: buffer.length,
      filePath
    };
  }

  function attachMedia(jid, msgId, mediaInfo) {
    const list = state.messages[jid];
    if (!list) return null;
    const msg = list.find((m) => m.id === msgId);
    if (!msg) return null;
    msg.media = {
      filename: mediaInfo.filename,
      mimetype: mediaInfo.mimetype,
      size: mediaInfo.size
    };
    scheduleSave();
    return msg;
  }

  function getMediaPath(filename) {
    if (typeof filename !== 'string' || !filename) return null;
    if (path.basename(filename) !== filename) return null;
    if (!SAFE_FILENAME_RE.test(filename) || filename.includes('..')) return null;
    const resolved = path.resolve(mediaDir, filename);
    const base = path.resolve(mediaDir) + path.sep;
    if (!resolved.startsWith(base)) return null;
    return resolved;
  }

  function markChatReadByRemote(jid) {
    if (!jid) return false;
    let changed = false;
    const targets = new Set([jid]);
    if (state.lidMap) {
      if (state.lidMap[jid]) targets.add(state.lidMap[jid]);
      for (const [lidKey, pnVal] of Object.entries(state.lidMap)) {
        if (pnVal === jid) targets.add(lidKey);
      }
    }
    for (const targetJid of targets) {
      const chat = state.chats[targetJid];
      if (chat && chat.unreadCount > 0) {
        chat.unreadCount = 0;
        changed = true;
      }
    }
    if (changed) scheduleSave();
    return changed;
  }

  function markChatRead(jid) {
    const chat = state.chats[jid];
    if (chat) {
      chat.unreadCount = 0;
      scheduleSave();
    }
    const list = state.messages[jid] || [];
    return list
      .filter((m) => !m.fromMe)
      .slice(-5)
      .map((m) => ({
        remoteJid: jid,
        id: m.id,
        ...(m.participant ? { participant: m.participant } : {})
      }));
  }

  function saveAvatarFile(jid, buffer) {
    if (!jid || !Buffer.isBuffer(buffer) || buffer.length === 0) return null;
    const hash = crypto.createHash('sha1').update(jid).digest('hex').slice(0, 16);
    const filename = `av_${hash}.jpg`;
    const filePath = path.join(avatarsDir, filename);
    const tmpPath = `${filePath}.tmp`;
    fs.writeFileSync(tmpPath, buffer);
    fs.renameSync(tmpPath, filePath);
    state.avatars[jid] = { filename, updatedAt: Date.now() };
    scheduleSave();
    return filename;
  }

  function markAvatarChecked(jid) {
    if (!jid) return;
    const prev = state.avatars[jid] || {};
    state.avatars[jid] = { filename: prev.filename || null, updatedAt: Date.now() };
    scheduleSave();
  }

  function getAvatarPath(filename) {
    if (typeof filename !== 'string' || !filename) return null;
    if (path.basename(filename) !== filename) return null;
    if (!SAFE_FILENAME_RE.test(filename) || filename.includes('..')) return null;
    const resolved = path.resolve(avatarsDir, filename);
    const base = path.resolve(avatarsDir) + path.sep;
    if (!resolved.startsWith(base)) return null;
    return resolved;
  }

  function getAvatarRecord(jid) {
    return state.avatars[jid] || null;
  }

  function resolveMappedJid(jid) {
    return state.lidMap[jid] || null;
  }

  function resolveDisplayName(jid, chat) {
    const contact = state.contacts[jid];
    const mappedJid = state.lidMap[jid];
    const mappedContact = mappedJid ? state.contacts[mappedJid] : null;
    const mappedChat = mappedJid ? state.chats[mappedJid] : null;

    const direct =
      contact?.name ||
      mappedContact?.name ||
      chat?.name ||
      mappedChat?.name ||
      contact?.verifiedName ||
      mappedContact?.verifiedName ||
      contact?.notify ||
      mappedContact?.notify;
    if (direct) return direct;

    const list = state.messages[jid];
    if (Array.isArray(list)) {
      for (let i = list.length - 1; i >= 0; i -= 1) {
        if (!list[i]?.fromMe && list[i]?.pushName) {
          return list[i].pushName;
        }
      }
    }

    if (jid.endsWith('@lid') && mappedJid) {
      return `+${mappedJid.split('@')[0]}`;
    }
    return jid.split('@')[0];
  }

  function getChats(limit = 50) {
    return Object.values(state.chats)
      .filter((c) => c && c.id && c.id !== 'status@broadcast' && !c.id.endsWith('@broadcast'))
      .map((c) => {
        const av = state.avatars[c.id] || (state.lidMap[c.id] ? state.avatars[state.lidMap[c.id]] : null);
        return {
          id: c.id,
          name: resolveDisplayName(c.id, c),
          isGroup: c.id.endsWith('@g.us'),
          avatar: av?.filename || null,
          unreadCount: c.unreadCount || 0,
          lastMessageTs: c.lastMessageTs || 0,
          lastMessageText: c.lastMessageText || '',
          lastMessageType: c.lastMessageType || null,
          lastMessageFromMe: Boolean(c.lastMessageFromMe)
        };
      })
      .sort((a, b) => b.lastMessageTs - a.lastMessageTs)
      .slice(0, limit);
  }

  function getMessage(jid, msgId) {
    const list = state.messages[jid] || [];
    return list.find((m) => m.id === msgId) || null;
  }

  function getMessages(jid, limit = 60) {
    const list = state.messages[jid] || [];
    return list.slice(-limit).map((m) => {
      if (!m || !m.mediaRef) return m;
      const { mediaRef: _omit, ...rest } = m;
      return rest;
    });
  }

  function getTotalUnread() {
    let total = 0;
    for (const chat of Object.values(state.chats)) {
      if (chat && typeof chat.unreadCount === 'number' && chat.unreadCount > 0) {
        total += chat.unreadCount;
      }
    }
    return total;
  }

  function getLastIncoming() {
    let latest = null;
    for (const [jid, list] of Object.entries(state.messages)) {
      if (!Array.isArray(list)) continue;
      for (let i = list.length - 1; i >= 0; i -= 1) {
        const msg = list[i];
        if (!msg || msg.fromMe) continue;
        if (!latest || msg.timestamp > latest.timestamp) {
          latest = {
            id: msg.id,
            jid,
            sender: resolveDisplayName(jid, state.chats[jid]),
            text: previewForMessage(msg),
            type: msg.type,
            timestamp: msg.timestamp
          };
        }
        break;
      }
    }
    return latest;
  }

  function clearSessionData() {
    state.contacts = {};
    state.chats = {};
    state.messages = {};
    state.lidMap = {};
    state.avatars = {};
    if (saveTimer) {
      clearTimeout(saveTimer);
      saveTimer = null;
    }
    for (const target of [storePath, qrPath]) {
      try {
        fs.rmSync(target, { force: true });
      } catch {
        // Ignore cleanup errors
      }
    }
  }

  return {
    runtimeDir,
    authDir,
    mediaDir,
    avatarsDir,
    storePath,
    qrPath,
    linkLid,
    resolveMappedJid,
    upsertContacts,
    upsertChats,
    upsertMessage,
    saveMediaFile,
    saveAvatarFile,
    markAvatarChecked,
    getAvatarPath,
    getAvatarRecord,
    attachMedia,
    getMediaPath,
    markChatRead,
    markChatReadByRemote,
    getChats,
    getMessage,
    getMessages,
    getTotalUnread,
    getLastIncoming,
    clearSessionData,
    flush
  };
}
