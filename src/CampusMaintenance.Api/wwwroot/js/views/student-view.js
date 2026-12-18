import { apiFetch } from '../api.js?v=5';
import { t, pickLocalized, getLang, QUICK_ISSUE_CHIPS } from '../i18n.js?v=6';
import {
  icon, escapeHtml, formatDateTime, statusBadge, priorityBadge, priorityStripeClass,
  categoryIconSvg, renderProgressStepperHtml, renderSkeletonCards, renderEmptyState,
  mountPhotoDropzone, setMobileNav, showToast, openDrawer, closeDrawer,
  renderRequestOverviewHtml, renderAuditTimelineHtml
} from '../ui-helpers.js?v=6';

export async function renderStudentView(container, ctx) {
  let activeTab = 'report';
  let buildings = [];
  let rooms = [];
  let categories = [];
  let myRequests = [];
  let statusFilter = '';
  let receipt = null;
  let editingQrLocation = false;

  // Draft preserved across validation/API errors (R01)
  const draft = {
    buildingId: '',
    floor: '',
    roomId: '',
    qrToken: ctx.pendingQrToken || '',
    qrRoomObj: null,
    categoryId: '',
    description: '',
    contact: ctx.user.email || ctx.user.phone || '',
    photos: [],
    emergencyAck: false,
    emergencyResult: null,
    duplicateHint: null,
    errors: {}
  };

  let emergencyTimer = null;

  function syncMobileNav() {
    const needsInfoCount = myRequests.filter(r => r.status === 'NeedsInformation').length;
    setMobileNav([
      {
        id: 'report', icon: 'plus', label: t('student.tabReport'), active: activeTab === 'report',
        onClick: () => { activeTab = 'report'; draw(); }
      },
      {
        id: 'mine', icon: 'clipboard', label: t('student.tabMyRequests'), active: activeTab === 'mine',
        badge: needsInfoCount,
        onClick: () => { activeTab = 'mine'; refreshRequests(); draw(); }
      }
    ]);
  }

  async function loadInitial() {
    container.innerHTML = renderSkeletonCards(3);
    const [bRes, rRes, cRes, reqRes] = await Promise.all([
      apiFetch('/api/catalogs/buildings'),
      apiFetch('/api/catalogs/rooms'),
      apiFetch('/api/catalogs/categories'),
      apiFetch('/api/requests')
    ]);
    buildings = bRes || [];
    rooms = rRes || [];
    categories = cRes || [];
    myRequests = reqRes || [];

    if (draft.qrToken) {
      const matched = rooms.find(r => r.qrToken.toLowerCase() === draft.qrToken.toLowerCase());
      if (matched) {
        draft.buildingId = String(matched.buildingId);
        draft.floor = String(matched.floor);
        draft.roomId = String(matched.id);
        draft.qrRoomObj = matched;
      }
      ctx.consumeQrToken?.();
    }
    draw();
  }

  async function refreshRequests() {
    myRequests = (await apiFetch('/api/requests')) || [];
    syncMobileNav();
    if (activeTab === 'mine') draw();
  }

  async function checkDuplicateHint() {
    if (!draft.roomId || !draft.categoryId) {
      draft.duplicateHint = null;
      updateDuplicateHintBox();
      return;
    }
    try {
      draft.duplicateHint = await apiFetch(`/api/requests/duplicate-hint?roomId=${draft.roomId}&categoryId=${draft.categoryId}`);
    } catch {
      draft.duplicateHint = null;
    }
    updateDuplicateHintBox();
  }

  function updateDuplicateHintBox() {
    const box = document.getElementById('duplicate-hint-box');
    if (!box) return;
    if (draft.duplicateHint?.hasOpenRequests) {
      const cat = pickLocalized(draft.duplicateHint.categoryName, draft.duplicateHint.categoryNameEn);
      box.className = 'banner banner-warning';
      box.innerHTML = `
        <div class="banner-title">${icon('info', 15)}<span>${escapeHtml(t('student.duplicateHintTitle'))}</span></div>
        <div>${escapeHtml(t('student.duplicateHintBody', {
          count: draft.duplicateHint.openCount,
          category: cat,
          room: draft.duplicateHint.roomLabel
        }))}</div>
      `;
    } else {
      box.className = 'hidden';
      box.innerHTML = '';
    }
  }

  async function checkEmergencyLive() {
    const desc = draft.description.trim();
    if (desc.length < 3) {
      draft.emergencyResult = null;
      updateEmergencyBox();
      return;
    }
    try {
      draft.emergencyResult = await apiFetch('/api/requests/check-emergency', {
        method: 'POST',
        body: { description: desc }
      });
    } catch {
      draft.emergencyResult = null;
    }
    updateEmergencyBox();
  }

  function updateEmergencyBox() {
    const box = document.getElementById('emergency-guardrail-box');
    if (!box) return;
    const res = draft.emergencyResult;
    if (res?.isPotentialEmergency) {
      const msg = getLang() === 'en' ? res.warningMessageEn : res.warningMessageVi;
      const digits = (res.emergencyHotline || '').replace(/[^0-9+]/g, '');
      box.className = 'banner banner-danger';
      box.innerHTML = `
        <div class="banner-title">${icon('alertTriangle', 15)}<span>${escapeHtml(res.emergencyHotline)}</span></div>
        <div>${escapeHtml(msg)}</div>
        ${digits ? `<div style="margin-top:10px;"><a href="tel:${escapeHtml(digits)}" class="btn btn-danger btn-sm">${icon('phone', 14)}<span>${escapeHtml(t('student.callHotline'))}</span></a></div>` : ''}
        <label class="checkbox-row">
          <input type="checkbox" id="emergency-ack-cb" ${draft.emergencyAck ? 'checked' : ''} />
          <span>${escapeHtml(t('student.emergencyAck'))}</span>
        </label>
      `;
      document.getElementById('emergency-ack-cb')?.addEventListener('change', e => {
        draft.emergencyAck = e.target.checked;
      });
    } else {
      box.className = 'hidden';
      box.innerHTML = '';
      draft.emergencyAck = false;
    }
  }

  function draw() {
    syncMobileNav();
    const filteredRooms = draft.buildingId
      ? rooms.filter(r => String(r.buildingId) === String(draft.buildingId))
      : [];
    const selectedCategory = categories.find(c => String(c.id) === String(draft.categoryId));
    const chips = selectedCategory
      ? (QUICK_ISSUE_CHIPS[selectedCategory.code]?.[getLang()] || QUICK_ISSUE_CHIPS.OTHER[getLang()])
      : [];
    const visibleRequests = statusFilter
      ? myRequests.filter(r => r.status === statusFilter)
      : myRequests;
    const needsInfoCount = myRequests.filter(r => r.status === 'NeedsInformation').length;

    container.innerHTML = `
      <div class="section-header">
        <div class="tabs">
          <button type="button" class="tab-btn ${activeTab === 'report' ? 'active' : ''}" data-st-tab="report">${icon('plus', 15)}<span>${escapeHtml(t('student.tabReport'))}</span></button>
          <button type="button" class="tab-btn ${activeTab === 'mine' ? 'active' : ''}" data-st-tab="mine">
            ${icon('clipboard', 15)}<span>${escapeHtml(t('student.tabMyRequests'))}</span>
            <span class="tab-count">${myRequests.length}</span>
            ${needsInfoCount > 0 ? `<span class="tab-count warn">${icon('helpCircle', 11)} ${needsInfoCount}</span>` : ''}
          </button>
        </div>
        ${activeTab === 'mine' ? `<button id="st-refresh" type="button" class="btn btn-outline btn-sm">${icon('refresh', 14)}<span>${escapeHtml(t('common.refresh'))}</span></button>` : ''}
      </div>

      ${activeTab === 'report'
        ? (receipt ? renderReceiptHtml() : renderFormHtml(filteredRooms, chips))
        : renderMyListHtml(visibleRequests)}
    `;

    container.querySelectorAll('[data-st-tab]').forEach(btn => {
      btn.addEventListener('click', () => {
        activeTab = btn.getAttribute('data-st-tab');
        if (activeTab === 'mine') refreshRequests();
        draw();
      });
    });

    document.getElementById('st-refresh')?.addEventListener('click', refreshRequests);

    if (activeTab === 'report') {
      if (receipt) {
        document.getElementById('receipt-view-btn')?.addEventListener('click', () => openRequestDetail(receipt.id));
        document.getElementById('receipt-new-btn')?.addEventListener('click', () => {
          receipt = null;
          draft.description = '';
          draft.photos = [];
          draft.emergencyAck = false;
          draft.emergencyResult = null;
          draft.errors = {};
          draw();
        });
      } else {
        wireReportForm();
        updateDuplicateHintBox();
        updateEmergencyBox();
      }
    } else {
      document.getElementById('st-status-filter')?.addEventListener('change', e => {
        statusFilter = e.target.value;
        draw();
      });
      document.getElementById('st-empty-cta')?.addEventListener('click', () => {
        activeTab = 'report';
        draw();
      });
      container.querySelectorAll('[data-req-id]').forEach(card => {
        card.addEventListener('click', () => openRequestDetail(Number(card.getAttribute('data-req-id'))));
      });
    }
  }

  function renderReceiptHtml() {
    return `
      <div class="card" style="max-width:680px;margin:0 auto;">
        <div class="banner banner-success">
          <div class="banner-title">${icon('checkCircle', 16)}<span>${escapeHtml(t('student.receiptTitle'))}</span></div>
          <div>${escapeHtml(t('student.receiptBody', { code: receipt.ticketCode }))}</div>
        </div>
        <div style="display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:10px;margin:14px 0;">
          <span class="room-signage">${escapeHtml(receipt.buildingCode)} · ${escapeHtml(receipt.roomNumber)} <span class="room-signage-floor">${escapeHtml(t('common.floor'))} ${receipt.floor}</span></span>
          ${statusBadge(receipt.status)}
        </div>
        ${renderProgressStepperHtml(receipt.status)}
        <p class="field-hint" style="margin-top:12px;">${escapeHtml(t('student.noSignOffNote'))}</p>
        <div class="action-row" style="margin-top:16px;">
          <button id="receipt-view-btn" type="button" class="btn btn-primary btn-lg">${icon('clipboard', 16)}<span>${escapeHtml(t('student.viewReceipt'))}</span></button>
          <button id="receipt-new-btn" type="button" class="btn btn-outline btn-lg">${icon('plus', 16)}<span>${escapeHtml(t('student.newAnother'))}</span></button>
        </div>
      </div>
    `;
  }

  function renderFormHtml(filteredRooms, chips) {
    const showQrLocked = Boolean(draft.qrRoomObj && !editingQrLocation);
    const recentItems = myRequests.slice(0, 4);
    const availableFloors = [...new Set(filteredRooms.map(r => Number(r.floor)))].sort((a, b) => a - b);
    const floorRooms = draft.floor
      ? filteredRooms.filter(r => String(r.floor) === String(draft.floor))
      : [];

    return `
      <div class="student-report-shell">
        <div class="card">
          <h2 class="card-title">${icon('wrench', 17)}<span>${escapeHtml(t('student.formTitle'))}</span></h2>
          <p class="muted" style="margin:0 0 16px;font-size:0.86rem;">${escapeHtml(t('student.formSubtitle'))}</p>

        <div id="duplicate-hint-box" class="hidden"></div>
        <div id="emergency-guardrail-box" class="hidden"></div>

        <form id="student-report-form" novalidate>
          ${showQrLocked ? `
            <div class="qr-location-card">
              <div>
                <div class="kv-label" style="color:var(--accent);">${icon('qrCode', 13)}<span>${escapeHtml(t('student.qrActive'))}</span></div>
                <div style="margin-top:5px;display:flex;align-items:center;gap:8px;flex-wrap:wrap;">
                  <span class="room-signage">${escapeHtml(draft.qrRoomObj.buildingCode)} · ${escapeHtml(draft.qrRoomObj.roomNumber)} <span class="room-signage-floor">${escapeHtml(t('common.floor'))} ${draft.qrRoomObj.floor}</span></span>
                  <span class="mono muted">${escapeHtml(draft.qrRoomObj.qrToken)}</span>
                </div>
              </div>
              <button type="button" id="btn-change-qr-room" class="btn btn-outline btn-sm">${escapeHtml(t('student.changeRoom'))}</button>
            </div>
          ` : `
            <div class="form-grid-3">
              <div class="field">
                <label for="f-building">${escapeHtml(t('student.building'))} <span class="req-star">*</span></label>
                <select id="f-building" class="select ${draft.errors.building ? 'error' : ''}">
                  <option value="">${escapeHtml(t('student.selectBuilding'))}</option>
                  ${buildings.map(b => `<option value="${b.id}" ${String(b.id) === String(draft.buildingId) ? 'selected' : ''}>${escapeHtml(b.code)} — ${escapeHtml(b.name)}</option>`).join('')}
                </select>
                ${draft.errors.building ? `<div class="field-error">${escapeHtml(draft.errors.building)}</div>` : ''}
              </div>

              <div class="field">
                <label for="f-floor">${escapeHtml(t('student.floor'))} <span class="req-star">*</span></label>
                <select id="f-floor" class="select ${draft.errors.floor ? 'error' : ''}" ${!draft.buildingId ? 'disabled' : ''}>
                  <option value="">${escapeHtml(t('student.selectFloor'))}</option>
                  ${availableFloors.map(f => `<option value="${f}" ${String(f) === String(draft.floor) ? 'selected' : ''}>${escapeHtml(t('common.floor'))} ${f}</option>`).join('')}
                </select>
                ${draft.errors.floor ? `<div class="field-error">${escapeHtml(draft.errors.floor)}</div>` : ''}
              </div>

              <div class="field">
                <label for="f-room">${escapeHtml(t('student.room'))} <span class="req-star">*</span></label>
                <select id="f-room" class="select ${draft.errors.room ? 'error' : ''}" ${!draft.floor ? 'disabled' : ''}>
                  <option value="">${escapeHtml(t('student.selectRoom'))}</option>
                  ${floorRooms.map(r => `<option value="${r.id}" ${String(r.id) === String(draft.roomId) ? 'selected' : ''}>${escapeHtml(r.buildingCode)}-${escapeHtml(r.roomNumber)}</option>`).join('')}
                </select>
                ${draft.errors.room ? `<div class="field-error">${escapeHtml(draft.errors.room)}</div>` : ''}
              </div>
            </div>
          `}

          <div class="field">
            <label>${escapeHtml(t('student.category'))} <span class="req-star">*</span></label>
            <div class="cat-tile-grid">
              ${categories.map(c => {
                const isActive = String(c.id) === String(draft.categoryId);
                return `
                  <button type="button" class="cat-tile ${isActive ? 'active' : ''}" data-cat-id="${c.id}">
                    <span class="cat-tile-icon">${categoryIconSvg(c.code)}</span>
                    <span>${escapeHtml(pickLocalized(c.name, c.nameEn))}</span>
                    ${isActive ? `<span class="cat-tile-check">${icon('check', 12)}</span>` : ''}
                  </button>
                `;
              }).join('')}
            </div>
            ${draft.errors.category ? `<div class="field-error">${escapeHtml(draft.errors.category)}</div>` : ''}
          </div>

          <div class="field">
            <label for="f-desc">${escapeHtml(t('student.description'))} <span class="req-star">*</span></label>
            ${chips.length > 0 ? `
              <div class="field-hint" style="margin-bottom:4px;">${escapeHtml(t('student.quickChips'))}:</div>
              <div class="chip-row">
                ${chips.map(ch => `<button type="button" class="quick-chip" data-quick-chip="${escapeHtml(ch)}">${icon('plus', 12)}<span>${escapeHtml(ch)}</span></button>`).join('')}
              </div>
            ` : ''}
            <textarea id="f-desc" class="textarea ${draft.errors.description ? 'error' : ''}" placeholder="${escapeHtml(t('student.descriptionPlaceholder'))}">${escapeHtml(draft.description)}</textarea>
            ${draft.errors.description ? `<div class="field-error">${escapeHtml(draft.errors.description)}</div>` : ''}
          </div>

          <div class="field">
            <div id="student-photo-dropzone"></div>
          </div>

          <div class="field">
            <label for="f-contact">${escapeHtml(t('student.contact'))} <span class="req-star">*</span></label>
            <input id="f-contact" class="input ${draft.errors.contact ? 'error' : ''}" value="${escapeHtml(draft.contact)}" />
            ${draft.errors.contact ? `<div class="field-error">${escapeHtml(draft.errors.contact)}</div>` : ''}
          </div>

            <div style="margin-top:16px;">
              <button id="f-submit" type="submit" class="btn btn-primary btn-lg btn-block">${icon('send', 16)}<span>${escapeHtml(t('student.submitBtn'))}</span></button>
            </div>
          </form>
        </div>

        <aside class="student-aside-sticky">
          <div class="card">
            <div class="section-header" style="margin-bottom:10px;">
              <h3 class="card-title" style="margin:0;font-size:0.92rem;">${icon('clipboard', 15)}<span>${escapeHtml(t('student.recentTitle'))}</span></h3>
              ${myRequests.length > 0 ? `<button type="button" id="st-aside-all" class="btn btn-ghost btn-sm">${escapeHtml(t('student.viewAllBtn'))} (${myRequests.length})</button>` : ''}
            </div>
            ${recentItems.length === 0
              ? `<div class="muted" style="font-size:0.82rem;">${escapeHtml(t('student.emptyTitle'))}</div>`
              : `
                <div class="mini-ticket-list">
                  ${recentItems.map(r => `
                    <button type="button" class="mini-ticket-item" data-aside-req-id="${r.id}">
                      <div style="display:flex;align-items:center;justify-content:space-between;gap:6px;">
                        <span class="mono" style="font-size:0.8rem;font-weight:800;">${escapeHtml(r.buildingCode)} · ${escapeHtml(r.roomNumber)}</span>
                        ${statusBadge(r.status)}
                      </div>
                      <div style="font-size:0.8rem;font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${escapeHtml(r.description)}</div>
                      <div class="muted mono" style="font-size:0.72rem;">${escapeHtml(r.ticketCode)}</div>
                    </button>
                  `).join('')}
                </div>
              `}
          </div>

          <div class="banner banner-info" style="margin-bottom:0;">
            <span class="inline-row" style="align-items:flex-start;">${icon('info', 15)}<span>${escapeHtml(t('student.noSignOffNote'))}</span></span>
          </div>
        </aside>
      </div>
    `;
  }

  function wireReportForm() {
    document.getElementById('st-aside-all')?.addEventListener('click', () => {
      activeTab = 'mine';
      refreshRequests();
      draw();
    });

    container.querySelectorAll('[data-aside-req-id]').forEach(btn => {
      btn.addEventListener('click', () => openRequestDetail(Number(btn.getAttribute('data-aside-req-id'))));
    });

    document.getElementById('btn-change-qr-room')?.addEventListener('click', () => {
      editingQrLocation = true;
      draw();
    });

    document.getElementById('f-building')?.addEventListener('change', e => {
      draft.buildingId = e.target.value;
      draft.floor = '';
      draft.roomId = '';
      draft.qrToken = '';
      draft.qrRoomObj = null;
      delete draft.errors.building;
      delete draft.errors.floor;
      delete draft.errors.room;
      draw();
      checkDuplicateHint();
    });

    document.getElementById('f-floor')?.addEventListener('change', e => {
      draft.floor = e.target.value;
      draft.roomId = '';
      delete draft.errors.floor;
      delete draft.errors.room;
      draw();
      checkDuplicateHint();
    });

    document.getElementById('f-room')?.addEventListener('change', e => {
      draft.roomId = e.target.value;
      delete draft.errors.room;
      checkDuplicateHint();
    });

    container.querySelectorAll('[data-cat-id]').forEach(btn => {
      btn.addEventListener('click', () => {
        draft.categoryId = btn.getAttribute('data-cat-id');
        delete draft.errors.category;
        draw();
        checkDuplicateHint();
      });
    });

    container.querySelectorAll('[data-quick-chip]').forEach(chip => {
      chip.addEventListener('click', () => {
        const text = chip.getAttribute('data-quick-chip');
        const descEl = document.getElementById('f-desc');
        if (!descEl) return;
        const current = draft.description.trim();
        draft.description = current ? `${current}. ${text}` : text;
        descEl.value = draft.description;
        delete draft.errors.description;
        checkEmergencyLive();
      });
    });

    const dropHost = document.getElementById('student-photo-dropzone');
    if (dropHost) {
      mountPhotoDropzone(dropHost, {
        files: draft.photos,
        max: 3,
        label: t('student.photos'),
        onChange: files => { draft.photos = files; }
      });
    }

    document.getElementById('f-contact')?.addEventListener('input', e => {
      draft.contact = e.target.value;
      delete draft.errors.contact;
    });

    document.getElementById('f-desc')?.addEventListener('input', e => {
      draft.description = e.target.value;
      delete draft.errors.description;
      clearTimeout(emergencyTimer);
      emergencyTimer = setTimeout(checkEmergencyLive, 350);
    });

    document.getElementById('student-report-form')?.addEventListener('submit', async e => {
      e.preventDefault();
      draft.errors = {};

      if (!draft.buildingId) draft.errors.building = t('student.missingBuildingError');
      if (draft.buildingId && !draft.floor) draft.errors.floor = t('student.missingFloorError');
      if (!draft.roomId) draft.errors.room = t('student.missingRoomError');
      if (!draft.categoryId) draft.errors.category = t('student.missingCategoryError');
      if (draft.description.trim().length < 5) draft.errors.description = t('student.shortDescError');
      if (!draft.contact.trim()) draft.errors.contact = t('student.missingContactError');

      if (Object.keys(draft.errors).length > 0) {
        draw(); // R01: Preserves all draft inputs & photos intact
        return;
      }

      const submitBtn = document.getElementById('f-submit');
      submitBtn.disabled = true;

      try {
        const fd = new FormData();
        fd.append('roomId', draft.roomId);
        fd.append('categoryId', draft.categoryId);
        fd.append('description', draft.description.trim());
        fd.append('reporterContact', draft.contact.trim());
        fd.append('emergencyAcknowledged', draft.emergencyAck ? 'true' : 'false');
        for (const f of draft.photos) fd.append('attachments', f);

        const created = await apiFetch('/api/requests', { method: 'POST', body: fd });
        receipt = created;
        myRequests = [created, ...myRequests];
        showToast(t('student.receiptTitle'), 'success');
        draw();
      } catch (ex) {
        if (ex.status === 422 && ex.details?.isPotentialEmergency) {
          draft.emergencyResult = {
            isPotentialEmergency: true,
            matchedKeywords: ex.details.matchedKeywords || [],
            emergencyHotline: ex.details.emergencyHotline || '',
            warningMessageVi: ex.message,
            warningMessageEn: ex.message
          };
          updateEmergencyBox();
          document.getElementById('emergency-guardrail-box')?.scrollIntoView({ behavior: 'smooth', block: 'center' });
          showToast(ex.message, 'warning');
        } else {
          showToast(ex.message, 'error');
        }
      } finally {
        if (submitBtn) submitBtn.disabled = false;
      }
    });
  }

  function renderMyListHtml(list) {
    return `
      <div class="banner banner-info">
        <span class="inline-row">${icon('info', 15)}<span>${escapeHtml(t('student.noSignOffNote'))}</span></span>
      </div>
      <div class="filter-bar">
        <select id="st-status-filter" class="select">
          <option value="">${escapeHtml(t('coord.colStatus'))}: ${escapeHtml(t('common.all'))}</option>
          ${['Received', 'NeedsInformation', 'Assigned', 'InProgress', 'Resolved', 'Closed', 'Cancelled'].map(s =>
            `<option value="${s}" ${statusFilter === s ? 'selected' : ''}>${escapeHtml(t(`status.${s}`))}</option>`
          ).join('')}
        </select>
      </div>

      ${list.length === 0
        ? renderEmptyState('clipboard', t('student.emptyTitle'), t('student.emptyHint'),
            `<button id="st-empty-cta" type="button" class="btn btn-primary" style="margin-top:8px;">${icon('plus', 15)}<span>${escapeHtml(t('student.tabReport'))}</span></button>`)
        : `
        <div class="request-list">
          ${list.map(r => `
            <article class="request-card ${priorityStripeClass(r.finalPriority)}" data-req-id="${r.id}">
              <div class="request-card-top">
                <span class="room-signage compact">${escapeHtml(r.buildingCode)} · ${escapeHtml(r.roomNumber)}</span>
                ${statusBadge(r.status)}
              </div>
              <div style="display:flex;justify-content:space-between;align-items:center;gap:8px;font-size:0.84rem;">
                <strong>${escapeHtml(pickLocalized(r.categoryName, r.categoryNameEn))}</strong>
                <span class="mono muted">${escapeHtml(r.ticketCode)}</span>
              </div>
              <div class="request-desc">${escapeHtml(r.description)}</div>
              ${renderProgressStepperHtml(r.status)}
              <div class="request-meta">
                <span>${priorityBadge(r.finalPriority)}</span>
                <span class="meta-item">${icon('wrench', 13)}<span>${escapeHtml(r.assignedTeamName ? pickLocalized(r.assignedTeamName, r.assignedTeamNameEn) : t('common.unassigned'))}</span></span>
                <span class="meta-item num">${icon('clock', 13)}<span>${formatDateTime(r.updatedAt || r.createdAt)}</span></span>
              </div>
            </article>
          `).join('')}
        </div>
      `}
    `;
  }

  async function openRequestDetail(id) {
    try {
      const req = await apiFetch(`/api/requests/${id}`);
      const latestQuestion = (req.statusLogs || []).filter(l => l.eventType === 'REQUEST_INFO').at(-1)?.note || '';

      const clarifyBlock = req.status === 'NeedsInformation' ? `
        <div class="detail-section tone-warning">
          <h4>${icon('helpCircle', 14)}<span>${escapeHtml(t('student.clarifyTitle'))}</span></h4>
          <p style="margin:0 0 10px;"><strong>${escapeHtml(latestQuestion)}</strong></p>
          <form id="clarify-form">
            <div class="field">
              <textarea id="clarify-text" class="textarea" required placeholder="${escapeHtml(t('student.clarifyPlaceholder'))}"></textarea>
            </div>
            <div class="field"><div id="clarify-photo-drop"></div></div>
            <button type="submit" class="btn btn-warning btn-lg btn-block">${icon('send', 15)}<span>${escapeHtml(t('student.clarifyBtn'))}</span></button>
          </form>
        </div>
      ` : '';

      const body = openDrawer(
        req.ticketCode,
        `${req.buildingCode} · ${req.roomNumber} · ${formatDateTime(req.createdAt)}`,
        renderRequestOverviewHtml(req) + clarifyBlock + renderAuditTimelineHtml(req.statusLogs)
      );

      let clarifyFiles = [];
      const drop = body.querySelector('#clarify-photo-drop');
      if (drop) {
        mountPhotoDropzone(drop, {
          files: [],
          max: 3,
          label: t('student.photos'),
          onChange: f => { clarifyFiles = f; }
        });
      }

      body.querySelector('#clarify-form')?.addEventListener('submit', async e => {
        e.preventDefault();
        const text = body.querySelector('#clarify-text').value.trim();
        if (text.length < 3) return;
        try {
          const fd = new FormData();
          fd.append('clarification', text);
          fd.append('rowVersion', req.rowVersion);
          for (const f of clarifyFiles) fd.append('attachments', f);
          await apiFetch(`/api/requests/${req.id}/clarify`, { method: 'POST', body: fd });
          showToast(t('student.clarifyBtn'), 'success');
          await refreshRequests();
          openRequestDetail(req.id);
        } catch (ex) {
          showToast(ex.message, 'error');
        }
      });
    } catch (ex) {
      showToast(ex.message, 'error');
      closeDrawer();
    }
  }

  await loadInitial();

  return {
    onLiveUpdate: () => refreshRequests(),
    rerender: () => draw()
  };
}
