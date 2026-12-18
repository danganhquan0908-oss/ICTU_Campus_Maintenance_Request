const TOKEN_KEY = 'cmr_jwt';
const USER_KEY = 'cmr_user';

export function getToken() {
  return localStorage.getItem(TOKEN_KEY) || '';
}

export function getSavedUser() {
  try {
    const raw = localStorage.getItem(USER_KEY);
    return raw ? JSON.parse(raw) : null;
  } catch {
    return null;
  }
}

export function saveSession(loginResponse) {
  localStorage.setItem(TOKEN_KEY, loginResponse.token);
  localStorage.setItem(USER_KEY, JSON.stringify({
    id: loginResponse.userId,
    accountCode: loginResponse.accountCode,
    fullName: loginResponse.fullName,
    role: loginResponse.role,
    email: loginResponse.email,
    phone: loginResponse.phone,
    maintenanceTeamId: loginResponse.maintenanceTeamId,
    maintenanceTeamCode: loginResponse.maintenanceTeamCode,
    maintenanceTeamName: loginResponse.maintenanceTeamName
  }));
}

export function clearSession() {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(USER_KEY);
}

export class ApiError extends Error {
  constructor(message, status, details = null) {
    super(message);
    this.status = status;
    this.details = details;
  }
}

export async function apiFetch(path, options = {}) {
  const headers = new Headers(options.headers || {});
  const token = getToken();
  if (token) headers.set('Authorization', `Bearer ${token}`);

  let body = options.body;
  if (body && !(body instanceof FormData) && typeof body === 'object') {
    headers.set('Content-Type', 'application/json');
    body = JSON.stringify(body);
  }

  const res = await fetch(path, { ...options, headers, body });
  const contentType = res.headers.get('content-type') || '';
  const payload = contentType.includes('json') ? await res.json().catch(() => null) : null;

  if (!res.ok) {
    if (res.status === 401 && path !== '/api/auth/login') {
      clearSession();
    }
    let msg = payload?.message;
    if (!msg && payload?.errors && typeof payload.errors === 'object') {
      const firstErrors = Object.values(payload.errors).flat().filter(Boolean);
      if (firstErrors.length > 0) msg = firstErrors.join(' ');
    }
    if (!msg) msg = payload?.title || `HTTP ${res.status}`;
    throw new ApiError(msg, res.status, payload?.details || payload?.errors || null);
  }

  return payload?.data !== undefined ? payload.data : payload;
}

export async function fetchAttachmentBlobUrl(url) {
  const token = getToken();
  const res = await fetch(url, {
    headers: token ? { Authorization: `Bearer ${token}` } : {}
  });
  if (!res.ok) return null;
  const blob = await res.blob();
  return URL.createObjectURL(blob);
}

let hubConnection = null;

export async function connectLiveHub(handlers = {}) {
  await disconnectLiveHub();
  const token = getToken();
  if (!token || typeof window.signalR === 'undefined') return;

  hubConnection = new window.signalR.HubConnectionBuilder()
    .withUrl('/hubs/maintenance', { accessTokenFactory: () => getToken() })
    .withAutomaticReconnect()
    .build();

  hubConnection.on('RequestCreated', payload => handlers.onRequestCreated?.(payload));
  hubConnection.on('RequestUpdated', payload => handlers.onRequestUpdated?.(payload));
  hubConnection.on('StaleResolvedAlert', payload => handlers.onStaleAlert?.(payload));
  hubConnection.onreconnecting(() => handlers.onStateChange?.(false));
  hubConnection.onreconnected(() => handlers.onStateChange?.(true));
  hubConnection.onclose(() => handlers.onStateChange?.(false));

  try {
    await hubConnection.start();
    handlers.onStateChange?.(true);
  } catch {
    handlers.onStateChange?.(false);
  }
}

export async function disconnectLiveHub() {
  if (hubConnection) {
    try { await hubConnection.stop(); } catch { /* ignore */ }
    hubConnection = null;
  }
}
