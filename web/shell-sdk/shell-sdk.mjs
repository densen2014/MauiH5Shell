function randomId() {
  const bytes = globalThis.crypto.getRandomValues(new Uint8Array(16));
  return Array.from(bytes, value => value.toString(16).padStart(2, "0")).join("");
}

function defaultChannel() {
  const page = globalThis.window;
  if (page?.location?.hostname === "0.0.0.1" &&
      ["https:", "app:"].includes(page.location.protocol)) {
    return page?.MauiH5Shell ?? page?.webkit?.messageHandlers?.MauiH5Shell;
  }
  return page?.chrome?.webview ?? page?.MauiH5Shell ?? page?.webkit?.messageHandlers?.MauiH5Shell;
}

export class NativeBridgeError extends Error {
  constructor(code, message) {
    super(message);
    this.name = "NativeBridgeError";
    this.code = code;
  }
}

export class ShellClient {
  constructor({ channel = defaultChannel(), timeoutMs = 15000, createId = randomId } = {}) {
    if (!Number.isFinite(timeoutMs) || timeoutMs <= 0 || timeoutMs > 2147483647) {
      throw new RangeError("timeoutMs must be positive.");
    }
    this.channel = channel;
    this.timeoutMs = timeoutMs;
    this.createId = createId;
    this.pending = new Map();
    this.disposed = false;
    this.onMessage = event => this.handleMessage(event.data);
    this.channel?.addEventListener?.("message", this.onMessage);
  }

  call(protocol, { payload = "", parameters = {}, timeoutMs = this.timeoutMs } = {}) {
    if (this.disposed) {
      return Promise.reject(new NativeBridgeError("disposed", "The native client is disposed."));
    }
    if (!this.channel) {
      return Promise.reject(new NativeBridgeError("unavailable", "The native channel is unavailable."));
    }
    if (typeof protocol !== "string" || !/^[a-z][a-z0-9]*$/.test(protocol) || typeof payload !== "string" ||
        !Number.isFinite(timeoutMs) || timeoutMs <= 0 || timeoutMs > 2147483647 ||
        !parameters || typeof parameters !== "object" || Array.isArray(parameters)) {
      return Promise.reject(new NativeBridgeError("invalid_request", "Invalid native request."));
    }

    let requestId;
    try {
      requestId = this.createId();
    } catch (error) {
      return Promise.reject(new NativeBridgeError("unavailable", "Cannot create a request ID."));
    }
    if (typeof requestId !== "string" || !requestId.trim() || requestId.length > 128 || this.pending.has(requestId)) {
      return Promise.reject(new NativeBridgeError("invalid_request", "A unique request ID is required."));
    }

    const query = new URLSearchParams();
    const names = new Set();
    for (const [key, value] of Object.entries(parameters)) {
      const normalized = key.toLowerCase();
      if (!key.trim() || normalized === "requestid" || (["tts", "scan", "reminder", "print", "printble"].includes(protocol) && normalized === "session") ||
          names.has(normalized) || typeof value !== "string") {
        return Promise.reject(new NativeBridgeError("invalid_request", "Invalid native request parameter."));
      }
      names.add(normalized);
      query.append(key, value);
    }
    query.set("requestId", requestId);
    let session = null;
    if (["tts", "scan", "reminder", "print", "printble"].includes(protocol)) {
      try {
        session = randomId();
      } catch {
        return Promise.reject(new NativeBridgeError("unavailable", "Cannot create a document session."));
      }
      query.set("session", session);
    }
    const request = `${protocol}://${encodeURIComponent(payload)}?${query}`;
    if (request.length > 8192) {
      return Promise.reject(new NativeBridgeError("invalid_request", "Native request is too long."));
    }

    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        this.pending.delete(requestId);
        reject(new NativeBridgeError("timeout", "The native request timed out."));
      }, timeoutMs);
      const requestState = { protocol, resolve, reject, timer, session, challenged: false };
      this.pending.set(requestId, requestState);
      try {
        this.send(request, requestId, requestState);
      } catch (error) {
        clearTimeout(timer);
        this.pending.delete(requestId);
        reject(new NativeBridgeError("transport_error", String(error)));
      }
    });
  }

  send(request, requestId, requestState) {
    const reply = this.channel.postMessage(request);
    if (reply && typeof reply.then === "function") {
      Promise.resolve(reply).then(
        result => {
          if (this.pending.get(requestId) === requestState) {
            this.handleMessage(result, requestId);
          }
        },
        error => {
          if (this.pending.get(requestId) === requestState) {
            clearTimeout(requestState.timer);
            this.pending.delete(requestId);
            requestState.reject(new NativeBridgeError("transport_error", String(error)));
          }
        }
      );
    }
  }

  handleMessage(result, expectedRequestId = null) {
    if (typeof result === "string") {
      try {
        result = JSON.parse(result);
      } catch {
        return;
      }
    }
    if (result?.type === "bridge-challenge") {
      const pending = this.pending.get(result.requestId);
      if (!pending || pending.challenged || pending.protocol !== result.protocol ||
          !pending.session || result.session !== pending.session ||
          (expectedRequestId !== null && expectedRequestId !== result.requestId) ||
          typeof result.challenge !== "string" || !/^[A-F0-9]{64}$/.test(result.challenge)) {
        return;
      }
      pending.challenged = true;
      try {
        this.send(`bridgeack://${result.challenge}?requestId=${encodeURIComponent(result.requestId)}`, result.requestId, pending);
      } catch (error) {
        clearTimeout(pending.timer);
        this.pending.delete(result.requestId);
        pending.reject(new NativeBridgeError("transport_error", String(error)));
      }
      return;
    }
    if (!result || typeof result !== "object" || typeof result.requestId !== "string" ||
        (expectedRequestId !== null && result.requestId !== expectedRequestId) ||
        typeof result.protocol !== "string" || typeof result.ok !== "boolean" ||
        !Object.hasOwn(result, "data") || !Object.hasOwn(result, "error")) {
      return;
    }
    const pending = this.pending.get(result.requestId);
    if (pending?.session && pending.session !== result.session) {
      return;
    }
    if (globalThis.window && typeof globalThis.CustomEvent === "function") {
      globalThis.window.dispatchEvent(new CustomEvent("mauih5shell:native-result", { detail: result }));
    }
    if (!pending || pending.protocol !== result.protocol) {
      return;
    }
    clearTimeout(pending.timer);
    this.pending.delete(result.requestId);
    if (result.ok) {
      pending.resolve(result.data);
    } else {
      pending.reject(new NativeBridgeError("native_error", typeof result.error === "string" ? result.error : "Native operation failed."));
    }
  }

  dispose() {
    if (this.disposed) {
      return;
    }
    this.disposed = true;
    this.channel?.removeEventListener?.("message", this.onMessage);
    for (const pending of this.pending.values()) {
      clearTimeout(pending.timer);
      pending.reject(new NativeBridgeError("disposed", "The native client is disposed."));
    }
    this.pending.clear();
  }
}
