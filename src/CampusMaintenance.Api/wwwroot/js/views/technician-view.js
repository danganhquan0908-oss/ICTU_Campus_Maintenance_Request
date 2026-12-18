import { apiFetch } from '../api.js?v=5';
import { t, pickLocalized, getLang, TECH_PROGRESS_CHIPS } from '../i18n.js?v=6';
import {
  icon, escapeHtml, formatDateTime, statusBadge, priorityBadge, priorityStripeClass,
  renderSkeletonCards, renderEmptyState, mountPhotoDropzone, setMobileNav,
  showToast, openDrawer, closeDrawer, hydratePrivatePhotos,
  renderRequestOverviewHtml, renderAuditTimelineHtml
} from '../ui-helpers.js?v=6';

export async function renderTechnicianView(container, ctx) {
  let statusFilter = 'active';
  let allTeamJobs = [];
  let jobs = [];
  let selectedJobId = null;
  let selectedDetail = null;
  let detailLoading = false;

  const isDesktopSplit = () => window.innerWidth > 960;

  function syncMobileNav() {
    setMobileNav([
      { id: 'active', icon: 'wrench', label: t('tech.tabActive'), active: statusFilter === 'active', onClick: () => { statusFilter = 'active'; refreshJobs(); } },
      { id: 'Resolved', icon: 'checkCircle', label: t('tech.tabResolved'), active: statusFilter === 'Resolved', onClick: () => { statusFilter = 'Resolved'; refreshJobs(); } },
      { id: '', icon: 'clipboard', label: t('tech.tabAll'), active: statusFilter === '', onClick: () => { statusFilter = ''; refreshJobs(); } }
    ]);
  }

  async function refreshJobs() {
    syncMobileNav();
    if (allTeamJobs.length === 0) container.innerHTML = renderSkeletonCards(3);
    allTeamJobs = (await apiFetch('/api/requests')) || [];
    jobs = statusFilter === 'active'
      ? allTeamJobs.filter(j => j.status === 'Assigned' || j.status === 'InProgress')
      : statusFilter === 'Resolved'
        ? allTeamJobs.filter(j => j.status === 'Resolved')
        : allTeamJobs;

    if (jobs.length === 0) {
      selectedJobId = null;
      selectedDetail = null;
      draw();
      return;
    }

    if (!selectedJobId || !jobs.some(j => j.id === selectedJobId)) {
      selectedJobId = jobs[0].id;
    }

    draw();
    if (isDesktopSplit() && selectedJobId) {
      await loadInlineDetail(selectedJobId);
    }
  }

  async function loadInlineDetail(id) {
    selectedJobId = id;
    detailLoading = true;
    renderDetailPane();
    try {
      selectedDetail = await apiFetch(`/api/requests/${id}`);
    } catch (ex) {
      selectedDetail = null;
      showToast(ex.message, 'error');
    } finally {
      detailLoading = false;
      renderDetailPane();
    }
  }

  function draw() {
    syncMobileNav();
    const assignedCount = allTeamJobs.filter(j => j.status === 'Assigned').length;
    const inProgCount = allTeamJobs.filter(j => j.status === 'InProgress').length;
    const resolvedCount = allTeamJobs.filter(j => j.status === 'Resolved').length;

    container.innerHTML = `
      <div class="section-header" style="margin-bottom:12px;">
        <div style="display:flex;align-items:center;gap:14px;flex-wrap:wrap;">
          <div>
            <h2 class="card-title" style="margin:0;">${icon('wrench', 17)}<span>${escapeHtml(t('tech.title'))}</span></h2>
            <div style="font-size:0.82rem;font-weight:700;color:var(--accent);margin-top:2px;">${escapeHtml(ctx.user.maintenanceTeamName || '—')}</div>
          </div>
          <div class="inline-stat-strip">
            <span class="inline-stat-pill">${escapeHtml(t('status.Assigned'))}: <strong>${assignedCount}</strong></span>
            <span class="inline-stat-pill">${escapeHtml(t('status.InProgress'))}: <strong style="color:var(--sky);">${inProgCount}</strong></span>
            <span class="inline-stat-pill">${escapeHtml(t('status.Resolved'))}: <strong style="color:var(--success);">${resolvedCount}</strong></span>
          </div>
        </div>

        <div class="action-row">
          <div class="tabs">
            <button type="button" class="tab-btn ${statusFilter === 'active' ? 'active' : ''}" data-t-tab="active">${icon('wrench', 14)}<span>${escapeHtml(t('tech.tabActive'))}</span><span class="tab-count">${assignedCount + inProgCount}</span></button>
            <button type="button" class="tab-btn ${statusFilter === 'Resolved' ? 'active' : ''}" data-t-tab="Resolved">${icon('checkCircle', 14)}<span>${escapeHtml(t('tech.tabResolved'))}</span><span class="tab-count">${resolvedCount}</span></button>
            <button type="button" class="tab-btn ${statusFilter === '' ? 'active' : ''}" data-t-tab="">${icon('clipboard', 14)}<span>${escapeHtml(t('tech.tabAll'))}</span><span class="tab-count">${allTeamJobs.length}</span></button>
          </div>
          <button id="t-refresh" type="button" class="btn btn-outline btn-sm">${icon('refresh', 14)}<span>${escapeHtml(t('common.refresh'))}</span></button>
        </div>
      </div>

      ${jobs.length === 0
        ? renderEmptyState('wrench', t('tech.emptyTitle'), t('tech.emptyHint'))
        : `
        <div class="master-detail-shell">
          <div class="master-pane">
            ${jobs.map(j => `
              <article class="request-card ${priorityStripeClass(j.finalPriority)} ${j.id === selectedJobId ? 'selected' : ''}" data-job-id="${j.id}">
                <div style="display:flex;align-items:flex-start;gap:11px;">
                  <div class="field-room-plate">
                    <span class="field-room-plate-kicker">${escapeHtml(t('student.room'))}</span>
                    <span class="field-room-plate-code">${escapeHtml(j.buildingCode)} · ${escapeHtml(j.roomNumber)}</span>
                    <span class="field-room-plate-floor">${escapeHtml(t('common.floor'))} ${j.floor}</span>
                  </div>
                  <div style="flex:1;min-width:0;display:flex;flex-direction:column;gap:5px;">
                    <div style="display:flex;align-items:center;gap:6px;flex-wrap:wrap;">
                      ${statusBadge(j.status)}
                      ${priorityBadge(j.finalPriority)}
                    </div>
                    <strong style="font-size:0.86rem;">${escapeHtml(pickLocalized(j.categoryName, j.categoryNameEn))}</strong>
                    <div class="request-desc">${escapeHtml(j.description)}</div>
                  </div>
                </div>
                ${j.accessNote ? `<div class="banner banner-info" style="margin:0;padding:7px 10px;font-size:0.8rem;"><span class="inline-row">${icon('key', 13)}<span>${escapeHtml(j.accessNote)}</span></span></div>` : ''}
                <div class="request-meta">
                  <span class="mono">${escapeHtml(j.ticketCode)}</span>
                  <span class="meta-item">${icon('user', 12)}<span>${escapeHtml(j.assignedTechnicianName || t('common.unassigned'))}</span></span>
                  <span class="meta-item num">${icon('clock', 12)}<span>${formatDateTime(j.createdAt)}</span></span>
                </div>
              </article>
            `).join('')}
          </div>

          <section class="detail-pane" id="tech-detail-pane"></section>
        </div>
      `}
    `;

    document.getElementById('t-refresh')?.addEventListener('click', refreshJobs);
    container.querySelectorAll('[data-t-tab]').forEach(btn => {
      btn.addEventListener('click', () => {
        statusFilter = btn.getAttribute('data-t-tab');
        refreshJobs();
      });
    });
    container.querySelectorAll('[data-job-id]').forEach(card => {
      card.addEventListener('click', () => {
        const id = Number(card.getAttribute('data-job-id'));
        if (isDesktopSplit()) {
          selectedJobId = id;
          container.querySelectorAll('[data-job-id]').forEach(c =>
            c.classList.toggle('selected', Number(c.getAttribute('data-job-id')) === id));
          loadInlineDetail(id);
        } else {
          openJobDrawer(id);
        }
      });
    });

    renderDetailPane();
  }

  function buildJobActionsHtml(req) {
    const progressChips = TECH_PROGRESS_CHIPS[getLang()] || TECH_PROGRESS_CHIPS.vi;
    if (req.status === 'Assigned') {
      return `
        <div class="detail-section tone-accent">
          <h4>${icon('play', 14)}<span>${escapeHtml(t('tech.startBtn'))}</span></h4>
          <form id="start-form">
            <div class="field">
              <input id="start-note" class="input" placeholder="${escapeHtml(t('common.optional'))}..." />
            </div>
            <button type="submit" class="btn btn-primary btn-lg btn-block">${icon('play', 15)}<span>${escapeHtml(t('tech.startBtn'))}</span></button>
          </form>
        </div>
      `;
    }
    if (req.status === 'InProgress') {
      return `
        <div class="detail-section">
          <h4>${icon('edit', 14)}<span>${escapeHtml(t('tech.progressTitle'))}</span></h4>
          <div class="chip-row">
            ${progressChips.map(c => `<button type="button" class="quick-chip" data-prog-chip="${escapeHtml(c)}">${icon('plus', 12)}<span>${escapeHtml(c)}</span></button>`).join('')}
          </div>
          <form id="progress-form">
            <div class="field">
              <input id="prog-note" class="input" required placeholder="VD: Đã kiểm tra, đang thay tụ quạt..." />
            </div>
            <button type="submit" class="btn btn-outline btn-block">${icon('send', 14)}<span>${escapeHtml(t('tech.progressBtn'))}</span></button>
          </form>
        </div>

        <div class="detail-section tone-success">
          <h4>${icon('checkCircle', 14)}<span>${escapeHtml(t('tech.resolveTitle'))}</span></h4>
          <form id="resolve-form">
            <div class="field">
              <label>${escapeHtml(t('tech.resolutionNote'))} <span class="req-star">*</span></label>
              <textarea id="res-note" class="textarea" required placeholder="${escapeHtml(t('tech.resolutionPlaceholder'))}"></textarea>
            </div>
            <div class="field"><div id="tech-after-dropzone"></div></div>
            <button type="submit" class="btn btn-success btn-lg btn-block">${icon('checkCircle', 15)}<span>${escapeHtml(t('tech.resolveBtn'))}</span></button>
          </form>
        </div>
      `;
    }
    return '';
  }

  function wireJobActions(hostEl, req, onUpdated) {
    let afterFiles = [];
    const dropHost = hostEl.querySelector('#tech-after-dropzone');
    if (dropHost) {
      mountPhotoDropzone(dropHost, {
        files: [],
        max: 3,
        label: t('tech.afterPhotos'),
        onChange: files => { afterFiles = files; }
      });
    }

    hostEl.querySelectorAll('[data-prog-chip]').forEach(chip => {
      chip.addEventListener('click', () => {
        const inp = hostEl.querySelector('#prog-note');
        if (inp) inp.value = chip.getAttribute('data-prog-chip');
      });
    });

    hostEl.querySelector('#start-form')?.addEventListener('submit', async e => {
      e.preventDefault();
      try {
        await apiFetch(`/api/requests/${req.id}/start`, {
          method: 'POST',
          body: { note: hostEl.querySelector('#start-note').value.trim() || null, rowVersion: req.rowVersion }
        });
        showToast(t('tech.startBtn'), 'success');
        await onUpdated();
      } catch (ex) { showToast(ex.message, 'error'); }
    });

    hostEl.querySelector('#progress-form')?.addEventListener('submit', async e => {
      e.preventDefault();
      try {
        await apiFetch(`/api/requests/${req.id}/progress-notes`, {
          method: 'POST',
          body: { note: hostEl.querySelector('#prog-note').value.trim(), rowVersion: req.rowVersion }
        });
        showToast(t('tech.progressBtn'), 'success');
        await onUpdated();
      } catch (ex) { showToast(ex.message, 'error'); }
    });

    hostEl.querySelector('#resolve-form')?.addEventListener('submit', async e => {
      e.preventDefault();
      try {
        const fd = new FormData();
        fd.append('resolutionNote', hostEl.querySelector('#res-note').value.trim());
        fd.append('rowVersion', req.rowVersion);
        for (const f of afterFiles) fd.append('attachments', f);

        await apiFetch(`/api/requests/${req.id}/resolve`, { method: 'POST', body: fd });
        showToast(t('tech.resolveBtn'), 'success');
        await onUpdated();
      } catch (ex) { showToast(ex.message, 'error'); }
    });
  }

  function renderDetailPane() {
    const pane = document.getElementById('tech-detail-pane');
    if (!pane) return;

    if (detailLoading) {
      pane.innerHTML = `<div class="detail-pane-body">${renderSkeletonCards(2)}</div>`;
      return;
    }
    if (!selectedDetail) {
      pane.innerHTML = `<div class="detail-pane-body">${renderEmptyState('clipboard', t('detail.info'), '')}</div>`;
      return;
    }

    const req = selectedDetail;
    pane.innerHTML = `
      <div class="detail-pane-header">
        <div style="min-width:0;">
          <div class="drawer-title mono">${escapeHtml(req.buildingCode)} · ${escapeHtml(req.roomNumber)} <span class="muted">(${escapeHtml(req.ticketCode)})</span></div>
          <div class="drawer-subtitle">${formatDateTime(req.createdAt)}</div>
        </div>
        ${statusBadge(req.status)}
      </div>
      <div class="detail-pane-body" id="tech-pane-body">
        ${renderRequestOverviewHtml(req) + buildJobActionsHtml(req) + renderAuditTimelineHtml(req.statusLogs)}
      </div>
    `;
    const bodyEl = pane.querySelector('#tech-pane-body');
    hydratePrivatePhotos(bodyEl);
    wireJobActions(bodyEl, req, async () => {
      await refreshJobs();
    });
  }

  async function openJobDrawer(id) {
    try {
      const req = await apiFetch(`/api/requests/${id}`);
      const body = openDrawer(
        `${req.buildingCode} · ${req.roomNumber} (${req.ticketCode})`,
        `${formatDateTime(req.createdAt)}`,
        renderRequestOverviewHtml(req) + buildJobActionsHtml(req) + renderAuditTimelineHtml(req.statusLogs)
      );
      wireJobActions(body, req, async () => {
        await refreshJobs();
        openJobDrawer(req.id);
      });
    } catch (ex) {
      showToast(ex.message, 'error');
      closeDrawer();
    }
  }

  await refreshJobs();

  return {
    onLiveUpdate: () => refreshJobs(),
    rerender: () => draw()
  };
}
