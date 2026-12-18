import { fetchAttachmentBlobUrl } from './api.js?v=5';
import { t, pickLocalized } from './i18n.js?v=6';

export function escapeHtml(str) {
  return String(str ?? '')
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

export function formatDateTime(iso) {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '—';
  return d.toLocaleString('vi-VN', {
    day: '2-digit', month: '2-digit', year: 'numeric',
    hour: '2-digit', minute: '2-digit'
  });
}

/**
 * Unified Lucide-compatible 24x24 vector stroke icon registry (Zero OS emojis).
 */
const ICON_PATHS = {
  plus: `<line x1="12" y1="5" x2="12" y2="19"/><line x1="5" y1="12" x2="19" y2="12"/>`,
  clipboard: `<rect x="8" y="2" width="8" height="4" rx="1" ry="1"/><path d="M16 4h2a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2h2"/><path d="M9 12h6"/><path d="M9 16h4"/>`,
  check: `<polyline points="20 6 9 17 4 12"/>`,
  checkCircle: `<path d="M22 11.08V12a10 10 0 1 1-5.93-9.14"/><polyline points="22 4 12 14.01 9 11.01"/>`,
  archive: `<rect width="20" height="5" x="2" y="3" rx="1"/><path d="M4 8v11a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8"/><path d="M10 12h4"/>`,
  barChart: `<line x1="18" y1="20" x2="18" y2="10"/><line x1="12" y1="20" x2="12" y2="4"/><line x1="6" y1="20" x2="6" y2="14"/>`,
  wrench: `<path d="M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.77-3.77a6 6 0 0 1-7.94 7.94l-6.91 6.91a2.12 2.12 0 0 1-3-3l6.91-6.91a6 6 0 0 1 7.94-7.94l-3.76 3.76z"/>`,
  settings: `<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z"/>`,
  building: `<rect width="16" height="20" x="4" y="2" rx="2"/><path d="M9 22v-4h6v4"/><path d="M8 6h.01"/><path d="M16 6h.01"/><path d="M12 6h.01"/><path d="M12 10h.01"/><path d="M12 14h.01"/><path d="M16 10h.01"/><path d="M16 14h.01"/><path d="M8 10h.01"/><path d="M8 14h.01"/>`,
  layers: `<polygon points="12 2 2 7 12 12 22 7 12 2"/><polyline points="2 17 12 22 22 17"/><polyline points="2 12 12 17 22 12"/>`,
  users: `<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M22 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/>`,
  user: `<path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2"/><circle cx="12" cy="7" r="4"/>`,
  printer: `<polyline points="6 9 6 2 18 2 18 9"/><path d="M6 18H4a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2h-2"/><rect width="12" height="8" x="6" y="14"/>`,
  qrCode: `<rect width="5" height="5" x="3" y="3" rx="1"/><rect width="5" height="5" x="16" y="3" rx="1"/><rect width="5" height="5" x="3" y="16" rx="1"/><path d="M21 16h-3a2 2 0 0 0-2 2v3"/><path d="M21 21v.01"/><path d="M12 7v3a2 2 0 0 1-2 2H7"/><path d="M3 12h.01"/><path d="M12 3h.01"/><path d="M12 16v.01"/><path d="M16 12h1"/><path d="M21 12v.01"/><path d="M12 21v-1"/>`,
  camera: `<path d="M14.5 4h-5L7 7H4a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2V9a2 2 0 0 0-2-2h-3l-2.5-3z"/><circle cx="12" cy="13" r="3"/>`,
  send: `<path d="m22 2-7 20-4-9-9-4Z"/><path d="M22 2 11 13"/>`,
  refresh: `<path d="M21 12a9 9 0 1 1-9-9c2.52 0 4.93 1 6.74 2.74L21 8"/><path d="M21 3v5h-5"/>`,
  search: `<circle cx="11" cy="11" r="8"/><path d="m21 21-4.3-4.3"/>`,
  moon: `<path d="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z"/>`,
  sun: `<circle cx="12" cy="12" r="4"/><path d="M12 2v2"/><path d="M12 20v2"/><path d="m4.93 4.93 1.41 1.41"/><path d="m17.66 17.66 1.41 1.41"/><path d="M2 12h2"/><path d="M20 12h2"/><path d="m6.34 17.66-1.41 1.41"/><path d="m19.07 4.93-1.41 1.41"/>`,
  x: `<line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/>`,
  alertTriangle: `<path d="m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3Z"/><line x1="12" y1="9" x2="12" y2="13"/><line x1="12" y1="17" x2="12.01" y2="17"/>`,
  phone: `<path d="M22 16.92v3a2 2 0 0 1-2.18 2 19.79 19.79 0 0 1-8.63-3.07 19.5 19.5 0 0 1-6-6 19.79 19.79 0 0 1-3.07-8.67A2 2 0 0 1 4.11 2h3a2 2 0 0 1 2 1.72 12.84 12.84 0 0 0 .7 2.81 2 2 0 0 1-.45 2.11L8.09 9.91a16 16 0 0 0 6 6l1.27-1.27a2 2 0 0 1 2.11-.45 12.84 12.84 0 0 0 2.81.7A2 2 0 0 1 22 16.92z"/>`,
  info: `<circle cx="12" cy="12" r="10"/><line x1="12" y1="16" x2="12" y2="12"/><line x1="12" y1="8" x2="12.01" y2="8"/>`,
  clock: `<circle cx="12" cy="12" r="10"/><polyline points="12 6 12 12 16 14"/>`,
  link: `<path d="M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71"/><path d="M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71"/>`,
  key: `<circle cx="7.5" cy="15.5" r="5.5"/><path d="m21 2-9.6 9.6"/><path d="m15.5 7.5 3 3L22 7l-3-3"/>`,
  history: `<path d="M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8"/><path d="M3 3v5h5"/><path d="M12 7v5l4 2"/>`,
  play: `<polygon points="6 3 20 12 6 21 6 3"/>`,
  edit: `<path d="M12 20h9"/><path d="M16.5 3.5a2.12 2.12 0 0 1 3 3L7 19l-4 1 1-4Z"/>`,
  ban: `<circle cx="12" cy="12" r="10"/><line x1="4.93" y1="4.93" x2="19.07" y2="19.07"/>`,
  target: `<circle cx="12" cy="12" r="10"/><circle cx="12" cy="12" r="6"/><circle cx="12" cy="12" r="2"/>`,
  repeat: `<path d="m17 2 4 4-4 4"/><path d="M3 11v-1a4 4 0 0 1 4-4h14"/><path d="m7 22-4-4 4-4"/><path d="M21 13v1a4 4 0 0 1-4 4H3"/>`,
  inbox: `<polyline points="22 12 16 12 14 15 10 15 8 12 2 12"/><path d="M5.45 5.11 2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z"/>`,
  columns: `<rect width="18" height="18" x="3" y="3" rx="2"/><line x1="9" y1="3" x2="9" y2="21"/><line x1="15" y1="3" x2="15" y2="21"/>`,
  list: `<line x1="8" y1="6" x2="21" y2="6"/><line x1="8" y1="12" x2="21" y2="12"/><line x1="8" y1="18" x2="21" y2="18"/><line x1="3" y1="6" x2="3.01" y2="6"/><line x1="3" y1="12" x2="3.01" y2="12"/><line x1="3" y1="18" x2="3.01" y2="18"/>`,
  helpCircle: `<circle cx="12" cy="12" r="10"/><path d="M9.09 9a3 3 0 0 1 5.83 1c0 2-3 3-3 3"/><line x1="12" y1="17" x2="12.01" y2="17"/>`,
  shield: `<path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>`,
  zap: `<polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/>`,
  logout: `<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/><polyline points="16 17 21 12 16 7"/><line x1="21" y1="12" x2="9" y2="12"/>`,
  mapPin: `<path d="M20 10c0 6-8 12-8 12s-8-6-8-12a8 8 0 0 1 16 0Z"/><circle cx="12" cy="10" r="3"/>`,
  arrowUpRight: `<line x1="7" y1="17" x2="17" y2="7"/><polyline points="7 7 17 7 17 17"/>`,
  bell: `<path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9"/><path d="M10.3 21a1.94 1.94 0 0 0 3.4 0"/>`,
  externalLink: `<path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"/><polyline points="15 3 21 3 21 9"/><line x1="10" y1="14" x2="21" y2="3"/>`,
  rotateCcw: `<path d="M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8"/><path d="M3 3v5h5"/>`,
  activity: `<polyline points="22 12 18 12 15 21 9 3 6 12 2 12"/>`
};

export function icon(name, size = 16, extraClass = '') {
  const path = ICON_PATHS[name] || ICON_PATHS.info;
  return `<svg class="ui-icon ${extraClass}" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.95" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${path}</svg>`;
}

export function categoryIconSvg(code) {
  const icons = {
    ELECTRICAL: `<svg class="ui-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.95" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polygon points="13 2 3 14 12 14 11 22 21 10 12 10 13 2"/></svg>`,
    PROJECTOR_AV: `<svg class="ui-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.95" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="2" y="7" width="20" height="10" rx="2"/><circle cx="15" cy="12" r="3"/><line x1="6" y1="12" x2="8" y2="12"/><line x1="6" y1="17" x2="6" y2="20"/><line x1="18" y1="17" x2="18" y2="20"/></svg>`,
    NETWORK: `<svg class="ui-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.95" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 12.55a11 11 0 0 1 14.08 0"/><path d="M1.42 9a16 16 0 0 1 21.16 0"/><path d="M8.53 16.11a6 6 0 0 1 6.95 0"/><line x1="12" y1="20" x2="12.01" y2="20"/></svg>`,
    HVAC: `<svg class="ui-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.95" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="2" y="4" width="20" height="8" rx="2"/><path d="M6 16c0 2-1.5 3-1.5 4"/><path d="M12 16c0 2-1.5 3-1.5 4"/><path d="M18 16c0 2-1.5 3-1.5 4"/></svg>`,
    FURNITURE: `<svg class="ui-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.95" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 12V6a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2v6"/><path d="M3 12h18v4H3z"/><line x1="5" y1="16" x2="5" y2="21"/><line x1="19" y1="16" x2="19" y2="21"/></svg>`,
    INFRA: `<svg class="ui-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.95" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 21V5a2 2 0 0 1 2-2h8a2 2 0 0 1 2 2v16"/><path d="M2 21h16"/><circle cx="13" cy="12" r="1"/></svg>`
  };
  return icons[code] || icon('wrench', 18);
}

export function statusBadge(status) {
  const iconNames = {
    Received: 'inbox',
    NeedsInformation: 'helpCircle',
    Assigned: 'arrowUpRight',
    InProgress: 'activity',
    Resolved: 'checkCircle',
    Closed: 'check',
    Cancelled: 'x'
  };
  return `<span class="badge status-${escapeHtml(status)}">${icon(iconNames[status] || 'info', 12)}<span>${escapeHtml(t(`status.${status}`))}</span></span>`;
}

export function priorityBadge(priority) {
  if (!priority) return `<span class="badge priority-Scheduled">${icon('clock', 11)}<span>${escapeHtml(t('common.notSet'))}</span></span>`;
  const dot = `<span class="prio-dot"></span>`;
  return `<span class="badge priority-${escapeHtml(priority)}">${dot}<span>${escapeHtml(t(`priority.${priority}`))}</span></span>`;
}

export function priorityStripeClass(priority) {
  return priority ? `prio-${priority}` : 'prio-None';
}

export function renderProgressStepperHtml(status) {
  const steps = ['Received', 'Assigned', 'InProgress', 'Resolved', 'Closed'];
  const indexMap = {
    Received: 0,
    NeedsInformation: 0,
    Assigned: 1,
    InProgress: 2,
    Resolved: 3,
    Closed: 4,
    Cancelled: -1
  };
  const currentIdx = indexMap[status] ?? 0;

  return `
    <div class="stepper" aria-label="Progress">
      ${steps.map((step, i) => {
        let cls = '';
        let symbol = `<span class="num">${i + 1}</span>`;
        if (status === 'Cancelled') {
          cls = i === 0 ? 'cancelled' : '';
          symbol = i === 0 ? icon('x', 12) : `<span class="num">${i + 1}</span>`;
        } else if (status === 'NeedsInformation' && i === 0) {
          cls = 'alert';
          symbol = icon('helpCircle', 12);
        } else if (i < currentIdx || (status === 'Closed' && i <= 4)) {
          cls = 'done';
          symbol = icon('check', 12);
        } else if (i === currentIdx) {
          cls = 'current';
        }
        return `
          <div class="step-item ${cls}">
            <div class="step-dot">${symbol}</div>
            <div class="step-label">${escapeHtml(t(`step.${step}`))}</div>
          </div>
        `;
      }).join('')}
    </div>
  `;
}

export function renderSkeletonCards(count = 4) {
  return `<div class="skeleton-grid">${Array.from({ length: count }, () => `<div class="skeleton-card"></div>`).join('')}</div>`;
}

export function renderEmptyState(iconName, title, hint, ctaHtml = '') {
  const iconMarkup = typeof iconName === 'string' && iconName.trim().startsWith('<svg')
    ? iconName
    : icon(ICON_PATHS[iconName] ? iconName : 'inbox', 26);
  return `
    <div class="empty-state">
      <div class="empty-state-icon">${iconMarkup}</div>
      <div class="empty-state-title">${escapeHtml(title)}</div>
      ${hint ? `<div class="empty-state-hint">${escapeHtml(hint)}</div>` : ''}
      ${ctaHtml}
    </div>
  `;
}

/**
 * Reusable 3-slot tactile photo dropzone with live thumbnails & remove buttons.
 */
export function mountPhotoDropzone(hostEl, { files = [], max = 3, label = '', onChange }) {
  let currentFiles = [...files];
  const objectUrls = new Map();

  function draw() {
    hostEl.innerHTML = `
      <div class="photo-drop-header">
        <label style="font-size:0.84rem;font-weight:700;">${escapeHtml(label)} <span class="muted mono">(${currentFiles.length}/${max})</span></label>
        <span class="field-hint mono">JPEG / PNG / WebP · ≤ 5MB</span>
      </div>
      <div class="photo-drop-grid">
        ${currentFiles.map((f, idx) => {
          if (!objectUrls.has(f)) objectUrls.set(f, URL.createObjectURL(f));
          return `
            <div class="photo-slot-preview">
              <img src="${objectUrls.get(f)}" alt="Selected photo ${idx + 1}" data-preview-idx="${idx}" />
              <button type="button" class="photo-remove-btn" data-remove-idx="${idx}" aria-label="Remove photo">${icon('x', 13)}</button>
            </div>
          `;
        }).join('')}
        ${currentFiles.length < max ? `
          <label class="photo-slot-add">
            ${icon('camera', 20)}
            <span>${escapeHtml(t('student.addPhoto'))}</span>
            <input type="file" accept="image/jpeg,image/png,image/webp" multiple class="hidden" data-drop-input />
          </label>
        ` : ''}
      </div>
    `;

    hostEl.querySelector('[data-drop-input]')?.addEventListener('change', e => {
      const picked = Array.from(e.target.files || []);
      for (const file of picked) {
        if (currentFiles.length >= max) {
          showToast(`Tối đa ${max} ảnh đính kèm.`, 'warning');
          break;
        }
        if (file.size > 5 * 1024 * 1024) {
          showToast(`${file.name}: vượt quá 5MB.`, 'error');
          continue;
        }
        currentFiles.push(file);
      }
      onChange?.(currentFiles);
      draw();
    });

    hostEl.querySelectorAll('[data-remove-idx]').forEach(btn => {
      btn.addEventListener('click', () => {
        const idx = Number(btn.getAttribute('data-remove-idx'));
        const [removed] = currentFiles.splice(idx, 1);
        if (removed && objectUrls.has(removed)) {
          URL.revokeObjectURL(objectUrls.get(removed));
          objectUrls.delete(removed);
        }
        onChange?.(currentFiles);
        draw();
      });
    });

    hostEl.querySelectorAll('[data-preview-idx]').forEach(img => {
      img.addEventListener('click', () => openLightbox(img.src));
    });
  }

  draw();
  return { getFiles: () => currentFiles };
}

/**
 * Deterministic visual QR-style SVG matrix for printable classroom QR posters (zero external library).
 */
export function generateQrSvg(text) {
  const size = 21;
  let seed = 2166136261;
  for (let i = 0; i < text.length; i++) {
    seed ^= text.charCodeAt(i);
    seed = Math.imul(seed, 16777619);
  }
  const nextBit = () => {
    seed ^= seed << 13;
    seed ^= seed >>> 17;
    seed ^= seed << 5;
    return (seed >>> 0) & 1;
  };
  const inFinder = (r, c) =>
    (r < 7 && c < 7) || (r < 7 && c >= size - 7) || (r >= size - 7 && c < 7);

  let rects = '';
  const drawFinder = (ox, oy) => {
    rects += `<rect x="${ox}" y="${oy}" width="7" height="7" fill="#0B1220"/>`;
    rects += `<rect x="${ox + 1}" y="${oy + 1}" width="5" height="5" fill="#FFFFFF"/>`;
    rects += `<rect x="${ox + 2}" y="${oy + 2}" width="3" height="3" fill="#0B1220"/>`;
  };
  drawFinder(0, 0);
  drawFinder(size - 7, 0);
  drawFinder(0, size - 7);

  for (let r = 0; r < size; r++) {
    for (let c = 0; c < size; c++) {
      if (inFinder(r, c)) continue;
      if (r === 6 || c === 6) {
        if ((r + c) % 2 === 0) rects += `<rect x="${c}" y="${r}" width="1" height="1" fill="#0B1220"/>`;
        continue;
      }
      if (nextBit()) rects += `<rect x="${c}" y="${r}" width="1" height="1" fill="#0B1220"/>`;
    }
  }
  return `<svg class="qr-poster-svg" viewBox="-1 -1 ${size + 2} ${size + 2}" xmlns="http://www.w3.org/2000/svg"><rect x="-1" y="-1" width="${size + 2}" height="${size + 2}" fill="#FFFFFF"/>${rects}</svg>`;
}

export function showToast(message, type = 'info') {
  const stack = document.getElementById('toast-container');
  if (!stack) return;
  const iconMap = {
    success: 'checkCircle',
    error: 'alertTriangle',
    warning: 'clock',
    info: 'bell'
  };
  const el = document.createElement('div');
  el.className = `toast ${type}`;
  el.innerHTML = `<span class="toast-icon">${icon(iconMap[type] || 'info', 15)}</span><span class="toast-text">${escapeHtml(message)}</span>`;
  stack.appendChild(el);
  setTimeout(() => el.remove(), 4200);
}

export function openDrawer(title, subtitle, bodyHtml) {
  document.getElementById('drawer-title').textContent = title;
  document.getElementById('drawer-subtitle').textContent = subtitle || '';
  const body = document.getElementById('drawer-body');
  body.innerHTML = bodyHtml;
  document.getElementById('drawer-backdrop').classList.remove('hidden');
  hydratePrivatePhotos(body);
  return body;
}

export function closeDrawer() {
  document.getElementById('drawer-backdrop').classList.add('hidden');
}

export function openQrModal(room) {
  const qrUrl = `${window.location.origin}/?qrToken=${encodeURIComponent(room.qrToken)}`;
  document.getElementById('qr-modal-title').textContent = `${room.buildingCode} - ${room.roomNumber} · ${room.qrToken}`;
  const body = document.getElementById('qr-modal-body');
  body.innerHTML = `
    <div class="qr-poster">
      <div class="qr-poster-head">ICTU · CAMPUS MAINTENANCE OPS</div>
      <div class="qr-poster-room mono">${escapeHtml(room.buildingCode)} · ${escapeHtml(room.roomNumber)}</div>
      <div class="muted" style="font-size:0.84rem;">${escapeHtml(room.buildingName)} · ${escapeHtml(t('common.floor'))} ${room.floor}</div>
      ${generateQrSvg(qrUrl)}
      <div class="mono" style="font-size:0.88rem;color:#2563eb;">${escapeHtml(room.qrToken)}</div>
      <div class="qr-poster-note">Quét mã QR để báo hỏng thiết bị phòng học dưới 60 giây<br/>Scan to report classroom faults under 60 seconds</div>
    </div>
    <div class="action-row no-print" style="margin-top:16px;justify-content:space-between;">
      <a href="/?qrToken=${encodeURIComponent(room.qrToken)}" class="btn btn-outline btn-sm">${icon('externalLink', 14)}<span>${escapeHtml(t('admin.testQrLink'))}</span></a>
      <button id="qr-print-btn" type="button" class="btn btn-primary btn-sm">${icon('printer', 14)}<span>${escapeHtml(t('admin.printPoster'))}</span></button>
    </div>
  `;
  document.getElementById('qr-modal').classList.remove('hidden');
  document.getElementById('qr-print-btn')?.addEventListener('click', () => window.print());
}

export function openLightbox(src) {
  const img = document.getElementById('lightbox-img');
  img.src = src;
  document.getElementById('lightbox').classList.remove('hidden');
}

export function hydratePrivatePhotos(container) {
  container.querySelectorAll('img[data-auth-src]').forEach(async img => {
    const url = img.getAttribute('data-auth-src');
    if (!url) return;
    const blobUrl = await fetchAttachmentBlobUrl(url);
    if (blobUrl) {
      img.src = blobUrl;
      img.addEventListener('click', () => openLightbox(blobUrl));
    }
  });
}

export function setMobileNav(items = []) {
  const nav = document.getElementById('mobile-nav');
  if (!nav) return;
  if (!items || items.length === 0) {
    nav.classList.add('hidden');
    nav.innerHTML = '';
    document.body.classList.remove('has-mobile-nav');
    return;
  }
  document.body.classList.add('has-mobile-nav');
  nav.classList.remove('hidden');
  nav.innerHTML = items.map(item => `
    <button type="button" class="mobile-nav-btn ${item.active ? 'active' : ''}" data-mnav="${escapeHtml(item.id)}">
      <span class="mobile-nav-icon">${ICON_PATHS[item.icon] ? icon(item.icon, 19) : item.icon}</span>
      <span>${escapeHtml(item.label)}</span>
      ${item.badge > 0 ? `<span class="mobile-nav-badge num">${item.badge}</span>` : ''}
    </button>
  `).join('');

  nav.querySelectorAll('[data-mnav]').forEach(btn => {
    const id = btn.getAttribute('data-mnav');
    const found = items.find(i => i.id === id);
    if (found?.onClick) btn.addEventListener('click', found.onClick);
  });
}

export function renderRequestOverviewHtml(req) {
  const reportedPhotos = (req.attachments || []).filter(a => a.stage !== 'AfterRepair');
  const afterPhotos = (req.attachments || []).filter(a => a.stage === 'AfterRepair');
  const catLabel = pickLocalized(req.categoryName, req.categoryNameEn);
  const teamLabel = req.assignedTeamName ? pickLocalized(req.assignedTeamName, req.assignedTeamNameEn) : t('common.unassigned');

  return `
    <div style="display:flex;gap:6px;flex-wrap:wrap;align-items:center;">
      ${statusBadge(req.status)}
      ${priorityBadge(req.finalPriority)}
      ${req.isStaleResolved ? `<span class="indicator-chip danger">${icon('clock', 12)}<span>${escapeHtml(t('coord.staleBadge', { d: req.resolvedWorkingDaysElapsed }))}</span></span>` : ''}
      ${req.duplicateOfTicketCode ? `<span class="indicator-chip">${icon('link', 12)}<span class="mono">${escapeHtml(req.duplicateOfTicketCode)}</span></span>` : ''}
    </div>

    <div class="detail-section" style="padding:12px 14px;">
      ${renderProgressStepperHtml(req.status)}
    </div>

    <div class="detail-section">
      <h4>${icon('info', 14)}<span>${escapeHtml(t('detail.info'))}</span></h4>
      <div class="kv-grid">
        <div><div class="kv-label">${escapeHtml(t('detail.location'))}</div><span class="room-signage compact mono">${escapeHtml(req.buildingCode)} · ${escapeHtml(req.roomNumber)} <span class="room-signage-floor">${escapeHtml(t('common.floor'))} ${req.floor}</span></span></div>
        <div><div class="kv-label">${escapeHtml(t('detail.category'))}</div><strong>${escapeHtml(catLabel)}</strong></div>
        <div><div class="kv-label">${escapeHtml(t('detail.reporter'))}</div>${escapeHtml(req.reporterName)} <span class="mono muted">(${escapeHtml(req.reporterAccountCode)})</span></div>
        <div><div class="kv-label">${escapeHtml(t('detail.contact'))}</div>${escapeHtml(req.reporterContact)}</div>
        <div><div class="kv-label">${escapeHtml(t('detail.team'))}</div>${escapeHtml(teamLabel)}</div>
        <div><div class="kv-label">${escapeHtml(t('detail.technician'))}</div>${escapeHtml(req.assignedTechnicianName || t('common.unassigned'))}</div>
      </div>
      ${req.accessNote ? `<div class="banner banner-info" style="margin:12px 0 0;padding:10px 12px;"><span class="inline-row">${icon('key', 14)}<strong>${escapeHtml(t('detail.accessNote'))}:</strong></span> ${escapeHtml(req.accessNote)}</div>` : ''}
    </div>

    <div class="detail-section">
      <h4>${icon('clipboard', 14)}<span>${escapeHtml(t('detail.description'))}</span></h4>
      <div style="white-space:pre-wrap;">${escapeHtml(req.description)}</div>
      ${reportedPhotos.length > 0 ? `
        <div style="margin-top:12px;">
          <div class="kv-label">${escapeHtml(t('detail.photosReported'))} (${reportedPhotos.length})</div>
          <div class="photo-grid">
            ${reportedPhotos.map(a => `<img class="photo-thumb" data-auth-src="${escapeHtml(a.fileUrl)}" alt="Fault photo" />`).join('')}
          </div>
        </div>
      ` : ''}
    </div>

    ${(req.resolutionNote || afterPhotos.length > 0) ? `
      <div class="detail-section tone-success">
        <h4>${icon('checkCircle', 14)}<span>${escapeHtml(t('detail.resolution'))}</span></h4>
        <div style="white-space:pre-wrap;">${escapeHtml(req.resolutionNote || '')}</div>
        ${req.resolvedAt ? `<div class="muted num" style="font-size:0.78rem;margin-top:4px;">${formatDateTime(req.resolvedAt)}</div>` : ''}
        ${afterPhotos.length > 0 ? `
          <div style="margin-top:12px;">
            <div class="kv-label">${escapeHtml(t('detail.photosAfter'))} (${afterPhotos.length})</div>
            <div class="photo-grid">
              ${afterPhotos.map(a => `<img class="photo-thumb" data-auth-src="${escapeHtml(a.fileUrl)}" alt="After repair photo" />`).join('')}
            </div>
          </div>
        ` : ''}
      </div>
    ` : ''}

    ${(req.status === 'Closed' || req.status === 'Cancelled') && req.closureReason ? `
      <div class="detail-section">
        <h4>${icon('archive', 14)}<span>${escapeHtml(t('detail.closure'))}</span></h4>
        <div>${escapeHtml(req.closureReason)}</div>
        <div class="muted num" style="font-size:0.78rem;margin-top:4px;">
          ${escapeHtml(req.closedByCoordinatorName || '')} · ${formatDateTime(req.closedAt)}
        </div>
      </div>
    ` : ''}
  `;
}

export function renderAuditTimelineHtml(logs = []) {
  return `
    <div class="detail-section">
      <h4>${icon('history', 14)}<span>${escapeHtml(t('detail.timeline'))}</span> <span class="muted mono">(${logs.length})</span></h4>
      <div class="timeline">
        ${logs.map(l => `
          <div class="timeline-item">
            <div class="timeline-head">
              <span>${escapeHtml(l.actorName || 'System')} <span class="muted" style="font-weight:500;">(${escapeHtml(l.actorRole || '')})</span></span>
              <span class="timeline-time">${formatDateTime(l.createdAt)}</span>
            </div>
            <div style="margin-top:4px;display:flex;flex-wrap:wrap;gap:6px;align-items:center;">
              <span class="event-pill mono">${escapeHtml(l.eventType)}</span>
              ${l.toStatus ? `<span class="inline-row">${l.fromStatus ? `<span class="muted" style="font-size:0.78rem;">${escapeHtml(t(`status.${l.fromStatus}`))} →</span>` : ''}${statusBadge(l.toStatus)}</span>` : ''}
            </div>
            ${l.note ? `<div class="muted" style="margin-top:5px;">${escapeHtml(l.note)}</div>` : ''}
          </div>
        `).join('')}
      </div>
    </div>
  `;
}
