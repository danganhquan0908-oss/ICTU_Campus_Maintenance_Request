import { apiFetch } from '../api.js?v=5';
import { t, pickLocalized } from '../i18n.js?v=6';
import {
  icon, escapeHtml, formatDateTime, statusBadge, priorityBadge, priorityStripeClass,
  renderSkeletonCards, renderEmptyState, setMobileNav,
  showToast, openDrawer, closeDrawer, renderRequestOverviewHtml, renderAuditTimelineHtml
} from '../ui-helpers.js?v=6';

export async function renderCoordinatorView(container) {
  setMobileNav([]);
  let navSection = 'active'; // active | verify | history | metrics
  let viewMode = 'kanban';   // kanban | table
  let filters = { status: '', buildingCode: '', teamId: '', priority: '', search: '', staleOnly: false };
  let summary = null;
  let requests = [];
  let buildings = [];
  let teams = [];

  async function loadAll() {
    container.innerHTML = renderSkeletonCards(6);
    const [bRes, tRes] = await Promise.all([
      apiFetch('/api/catalogs/buildings'),
      apiFetch('/api/catalogs/teams')
    ]);
    buildings = bRes || [];
    teams = tRes || [];
    await refreshData();
  }

  async function refreshData() {
    const qs = new URLSearchParams();
    if (navSection === 'history') {
      qs.set('scope', 'history');
    } else if (navSection === 'verify') {
      qs.set('scope', 'active');
      qs.set('status', 'Resolved');
    } else {
      qs.set('scope', 'active');
      if (filters.status) qs.set('status', filters.status);
    }

    if (filters.buildingCode) qs.set('buildingCode', filters.buildingCode);
    if (filters.teamId) qs.set('teamId', filters.teamId);
    if (filters.priority) qs.set('priority', filters.priority);
    if (filters.search.trim()) qs.set('search', filters.search.trim());
    if (filters.staleOnly) qs.set('staleOnly', 'true');

    const [sumRes, listRes] = await Promise.all([
      apiFetch('/api/requests/summary'),
      apiFetch(`/api/requests?${qs.toString()}`)
    ]);
    summary = sumRes;
    requests = listRes || [];
    draw();
  }

  function hasActiveFilters() {
    return Boolean(filters.status || filters.buildingCode || filters.teamId || filters.priority || filters.search.trim() || filters.staleOnly);
  }

  function draw() {
    const activeTotal = summary
      ? (summary.receivedCount + summary.needsInformationCount + summary.assignedCount + summary.inProgressCount + summary.resolvedCount)
      : 0;
    const historyTotal = summary ? (summary.closedCount + summary.cancelledCount) : 0;

    container.innerHTML = `
      <div class="workspace-shell">
        <aside class="side-rail">
          <div class="rail-header">
            <div class="rail-title">${icon('activity', 16)}<span>${escapeHtml(t('coord.railTitle'))}</span></div>
            <div class="rail-sub">${escapeHtml(t('coord.railSub'))}</div>
          </div>

          <button type="button" class="rail-item ${navSection === 'active' ? 'active' : ''}" data-c-nav="active">
            <span class="rail-item-label">${icon('inbox', 15)}<span>${escapeHtml(t('coord.navActive'))}</span></span>
            <span class="rail-count">${activeTotal}</span>
          </button>

          <button type="button" class="rail-item ${navSection === 'verify' ? 'active' : ''}" data-c-nav="verify">
            <span class="rail-item-label">${icon('checkCircle', 15)}<span>${escapeHtml(t('coord.navVerify'))}</span></span>
            <span class="rail-count ${summary?.staleResolvedCount > 0 ? 'danger' : ''}">${summary?.resolvedCount ?? 0}</span>
          </button>

          <button type="button" class="rail-item ${navSection === 'history' ? 'active' : ''}" data-c-nav="history">
            <span class="rail-item-label">${icon('archive', 15)}<span>${escapeHtml(t('coord.navHistory'))}</span></span>
            <span class="rail-count">${historyTotal}</span>
          </button>

          <button type="button" class="rail-item ${navSection === 'metrics' ? 'active' : ''}" data-c-nav="metrics">
            <span class="rail-item-label">${icon('barChart', 15)}<span>${escapeHtml(t('coord.navMetrics'))}</span></span>
          </button>

          ${summary ? `
            <div class="rail-footer">
              <div class="rail-stat-row"><span>${escapeHtml(t('coord.kpiReceived'))}</span><strong class="mono">${summary.receivedCount}</strong></div>
              <div class="rail-stat-row"><span>${escapeHtml(t('coord.kpiInFlight'))}</span><strong class="mono">${summary.assignedCount + summary.inProgressCount}</strong></div>
              <div class="rail-stat-row"><span>${escapeHtml(t('coord.kpiClosed'))}</span><strong class="mono" style="color:var(--success);">${summary.closedCount}</strong></div>
            </div>
          ` : ''}
        </aside>

        <section style="min-width:0;">
          ${summary?.staleResolvedCount > 0 && navSection !== 'metrics' ? `
            <div class="banner banner-danger" style="display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:10px;">
              <div class="inline-row">${icon('clock', 16)}<strong>${escapeHtml(t('coord.staleBanner', { n: summary.staleResolvedCount }))}</strong></div>
              <button type="button" id="btn-jump-stale" class="btn btn-danger btn-sm">${escapeHtml(t('coord.viewStaleBtn'))}</button>
            </div>
          ` : ''}

          ${navSection === 'metrics' ? renderMetricsSectionHtml() : renderQueueSectionHtml()}
        </section>
      </div>
    `;

    container.querySelectorAll('[data-c-nav]').forEach(btn => {
      btn.addEventListener('click', () => {
        navSection = btn.getAttribute('data-c-nav');
        filters.status = '';
        filters.staleOnly = false;
        refreshData();
      });
    });

    document.getElementById('btn-jump-stale')?.addEventListener('click', () => {
      navSection = 'verify';
      filters.staleOnly = true;
      refreshData();
    });

    document.getElementById('c-refresh')?.addEventListener('click', refreshData);

    document.getElementById('c-clear-filters')?.addEventListener('click', () => {
      filters = { status: '', buildingCode: '', teamId: '', priority: '', search: '', staleOnly: false };
      refreshData();
    });

    container.querySelectorAll('[data-view-mode]').forEach(btn => {
      btn.addEventListener('click', () => {
        viewMode = btn.getAttribute('data-view-mode');
        draw();
      });
    });

    document.getElementById('c-status')?.addEventListener('change', e => { filters.status = e.target.value; refreshData(); });
    document.getElementById('c-building')?.addEventListener('change', e => { filters.buildingCode = e.target.value; refreshData(); });
    document.getElementById('c-team')?.addEventListener('change', e => { filters.teamId = e.target.value; refreshData(); });
    document.getElementById('c-priority')?.addEventListener('change', e => { filters.priority = e.target.value; refreshData(); });

    let searchDebounce = null;
    document.getElementById('c-search')?.addEventListener('input', e => {
      filters.search = e.target.value;
      clearTimeout(searchDebounce);
      searchDebounce = setTimeout(refreshData, 280);
    });

    container.querySelectorAll('[data-req-id]').forEach(el => {
      el.addEventListener('click', () => openCoordinatorDetail(Number(el.getAttribute('data-req-id'))));
    });
  }

  function clampPct(val, max) {
    if (!max || max <= 0) return 0;
    return Math.max(val > 0 ? 8 : 0, Math.min(100, Math.round((val / max) * 100)));
  }

  function renderMetricsSectionHtml() {
    if (!summary) return renderSkeletonCards(4);
    const totalAll = Math.max(
      1,
      summary.receivedCount + summary.needsInformationCount + summary.assignedCount +
      summary.inProgressCount + summary.resolvedCount + summary.closedCount + summary.cancelledCount
    );
    const inFlight = summary.assignedCount + summary.inProgressCount;
    const assignBarPct = summary.medianAssignmentMinutes !== null
      ? Math.max(10, Math.min(100, Math.round(100 - Math.min(summary.medianAssignmentMinutes, 120) / 1.4)))
      : 0;
    const verifyBarPct = summary.medianVerificationHours !== null
      ? Math.max(10, Math.min(100, Math.round(100 - Math.min(summary.medianVerificationHours, 72) * 1.2)))
      : 0;

    return `
      <div class="section-header">
        <h2 class="card-title" style="margin:0;">${icon('barChart', 18)}<span>${escapeHtml(t('coord.kpiMetrics'))}</span></h2>
        <button id="c-refresh" type="button" class="btn btn-outline btn-sm">${icon('refresh', 14)}<span>${escapeHtml(t('common.refresh'))}</span></button>
      </div>

      <div class="kpi-grid cols-6">
        <div class="kpi-card">
          <div class="kpi-head"><div class="kpi-label">${escapeHtml(t('coord.kpiReceived'))}</div><span class="kpi-code">NEW</span></div>
          <div class="kpi-value">${summary.receivedCount}</div>
          <div class="kpi-bar-track"><div class="kpi-bar-fill" style="width:${clampPct(summary.receivedCount, totalAll)}%;"></div></div>
        </div>
        <div class="kpi-card">
          <div class="kpi-head"><div class="kpi-label">${escapeHtml(t('coord.kpiNeedsInfo'))}</div><span class="kpi-code">INFO</span></div>
          <div class="kpi-value">${summary.needsInformationCount}</div>
          <div class="kpi-bar-track"><div class="kpi-bar-fill warning" style="width:${clampPct(summary.needsInformationCount, totalAll)}%;"></div></div>
        </div>
        <div class="kpi-card">
          <div class="kpi-head"><div class="kpi-label">${escapeHtml(t('coord.kpiInFlight'))}</div><span class="kpi-code">OPS</span></div>
          <div class="kpi-value">${inFlight}</div>
          <div class="kpi-bar-track"><div class="kpi-bar-fill sky" style="width:${clampPct(inFlight, totalAll)}%;"></div></div>
          <div class="kpi-sub">${escapeHtml(t('coord.inFlightSub', { assigned: summary.assignedCount, inProgress: summary.inProgressCount }))}</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-head"><div class="kpi-label">${escapeHtml(t('coord.kpiResolved'))}</div><span class="kpi-code">VERIFY</span></div>
          <div class="kpi-value" style="color:var(--success);">${summary.resolvedCount}</div>
          <div class="kpi-bar-track"><div class="kpi-bar-fill success" style="width:${clampPct(summary.resolvedCount, totalAll)}%;"></div></div>
        </div>
        <div class="kpi-card ${summary.staleResolvedCount > 0 ? 'alert' : ''}">
          <div class="kpi-head"><div class="kpi-label">${escapeHtml(t('coord.kpiStale'))}</div><span class="kpi-code">SLA</span></div>
          <div class="kpi-value">${summary.staleResolvedCount}</div>
          <div class="kpi-bar-track"><div class="kpi-bar-fill danger" style="width:${clampPct(summary.staleResolvedCount, Math.max(1, summary.resolvedCount))}%;"></div></div>
        </div>
        <div class="kpi-card">
          <div class="kpi-head"><div class="kpi-label">${escapeHtml(t('coord.kpiClosed'))}</div><span class="kpi-code">DONE</span></div>
          <div class="kpi-value">${summary.closedCount}</div>
          <div class="kpi-bar-track"><div class="kpi-bar-fill success" style="width:${clampPct(summary.closedCount, totalAll)}%;"></div></div>
          <div class="kpi-sub">${escapeHtml(t('coord.cancelledSub', { n: summary.cancelledCount }))}</div>
        </div>
      </div>

      <div class="card">
        <h3 class="card-title">${icon('target', 16)}<span>${escapeHtml(t('coord.metricsHeading'))}</span></h3>
        <p class="muted" style="margin:0 0 16px;font-size:0.84rem;">${escapeHtml(t('coord.metricsSub'))}</p>
        <div class="kpi-grid cols-5" style="margin-bottom:0;">
          <div class="kpi-card">
            <div class="kpi-head"><div class="kpi-label">${escapeHtml(t('coord.metricAssignTime'))}</div><span class="kpi-code">SM-1</span></div>
            <div class="kpi-value">${summary.medianAssignmentMinutes !== null ? `${summary.medianAssignmentMinutes}m` : '—'}</div>
            <div class="kpi-bar-track"><div class="kpi-bar-fill sky" style="width:${assignBarPct}%;"></div></div>
          </div>
          <div class="kpi-card">
            <div class="kpi-head"><div class="kpi-label">${escapeHtml(t('coord.metricClarify'))}</div><span class="kpi-code">SM-2</span></div>
            <div class="kpi-value">${summary.clarificationRatePercent}%</div>
            <div class="kpi-bar-track"><div class="kpi-bar-fill warning" style="width:${Math.min(100, summary.clarificationRatePercent)}%;"></div></div>
          </div>
          <div class="kpi-card">
            <div class="kpi-head"><div class="kpi-label">${escapeHtml(t('coord.metricUpdate'))}</div><span class="kpi-code">SM-3</span></div>
            <div class="kpi-value">${summary.progressUpdateRatePercent}%</div>
            <div class="kpi-bar-track"><div class="kpi-bar-fill success" style="width:${Math.min(100, summary.progressUpdateRatePercent)}%;"></div></div>
          </div>
          <div class="kpi-card">
            <div class="kpi-head"><div class="kpi-label">${escapeHtml(t('coord.metricRework'))}</div><span class="kpi-code">SM-4</span></div>
            <div class="kpi-value">${summary.reworkRatePercent}%</div>
            <div class="kpi-bar-track"><div class="kpi-bar-fill danger" style="width:${Math.min(100, summary.reworkRatePercent)}%;"></div></div>
          </div>
          <div class="kpi-card">
            <div class="kpi-head"><div class="kpi-label">${escapeHtml(t('coord.metricVerifyTime'))}</div><span class="kpi-code">SM-5</span></div>
            <div class="kpi-value">${summary.medianVerificationHours !== null ? `${summary.medianVerificationHours}h` : '—'}</div>
            <div class="kpi-bar-track"><div class="kpi-bar-fill success" style="width:${verifyBarPct}%;"></div></div>
          </div>
        </div>
      </div>
    `;
  }

  function renderQueueSectionHtml() {
    const showKanbanOption = navSection === 'active';
    const effectiveMode = showKanbanOption ? viewMode : (navSection === 'history' ? 'table' : 'cards');
    const headingIcon = navSection === 'verify' ? 'checkCircle' : navSection === 'history' ? 'archive' : 'inbox';
    const headingText = navSection === 'verify'
      ? t('coord.navVerify')
      : navSection === 'history'
        ? t('coord.navHistory')
        : t('coord.navActive');

    return `
      <div class="section-header">
        <h2 class="card-title" style="margin:0;">
          ${icon(headingIcon, 17)}
          <span>${escapeHtml(headingText)}</span>
          <span class="rail-count">${requests.length}</span>
        </h2>

        <div class="action-row">
          ${showKanbanOption ? `
            <div class="tabs">
              <button type="button" class="tab-btn ${viewMode === 'kanban' ? 'active' : ''}" data-view-mode="kanban">${icon('columns', 14)}<span>${escapeHtml(t('coord.viewKanban'))}</span></button>
              <button type="button" class="tab-btn ${viewMode === 'table' ? 'active' : ''}" data-view-mode="table">${icon('list', 14)}<span>${escapeHtml(t('coord.viewTable'))}</span></button>
            </div>
          ` : ''}
          <button id="c-refresh" type="button" class="btn btn-outline btn-sm">${icon('refresh', 14)}<span>${escapeHtml(t('common.refresh'))}</span></button>
        </div>
      </div>

      <div class="filter-bar">
        <div class="search-input-wrap">
          <span class="search-icon">${icon('search', 14)}</span>
          <input id="c-search" class="input" placeholder="${escapeHtml(t('common.search'))}" value="${escapeHtml(filters.search)}" />
        </div>
        ${navSection === 'active' ? `
          <select id="c-status" class="select">
            <option value="">${escapeHtml(t('coord.colStatus'))}: ${escapeHtml(t('common.all'))}</option>
            ${['Received', 'NeedsInformation', 'Assigned', 'InProgress', 'Resolved'].map(s =>
              `<option value="${s}" ${filters.status === s ? 'selected' : ''}>${escapeHtml(t(`status.${s}`))}</option>`
            ).join('')}
          </select>
        ` : ''}
        <select id="c-building" class="select">
          <option value="">${escapeHtml(t('student.building'))}: ${escapeHtml(t('common.all'))}</option>
          ${buildings.map(b => `<option value="${escapeHtml(b.code)}" ${filters.buildingCode === b.code ? 'selected' : ''}>${escapeHtml(b.code)} — ${escapeHtml(b.name)}</option>`).join('')}
        </select>
        <select id="c-team" class="select">
          <option value="">${escapeHtml(t('coord.team'))}: ${escapeHtml(t('common.all'))}</option>
          ${teams.map(tm => `<option value="${tm.id}" ${String(filters.teamId) === String(tm.id) ? 'selected' : ''}>${escapeHtml(pickLocalized(tm.name, tm.nameEn))}</option>`).join('')}
        </select>
        <select id="c-priority" class="select">
          <option value="">${escapeHtml(t('coord.priority'))}: ${escapeHtml(t('common.all'))}</option>
          ${['Urgent', 'Routine', 'Scheduled'].map(p => `<option value="${p}" ${filters.priority === p ? 'selected' : ''}>${escapeHtml(t(`priority.${p}`))}</option>`).join('')}
        </select>
        ${hasActiveFilters() ? `<button id="c-clear-filters" type="button" class="btn btn-ghost btn-sm">${icon('x', 13)}<span>${escapeHtml(t('common.clearFilters'))}</span></button>` : ''}
      </div>

      ${requests.length === 0
        ? renderEmptyState('inbox', t('common.empty'), '')
        : effectiveMode === 'kanban'
          ? renderKanbanHtml()
          : effectiveMode === 'table'
            ? renderTableHtml()
            : `<div class="request-list">${requests.map(renderCardHtml).join('')}</div>`}
    `;
  }

  function renderKanbanHtml() {
    const columns = ['Received', 'NeedsInformation', 'Assigned', 'InProgress', 'Resolved'];
    return `
      <div class="kanban-board">
        ${columns.map(col => {
          const items = requests.filter(r => r.status === col);
          return `
            <div class="kanban-col">
              <div class="kanban-col-head">
                <span>${statusBadge(col)}</span>
                <span class="rail-count">${items.length}</span>
              </div>
              ${items.length === 0
                ? `<div class="kanban-empty">${icon('inbox', 18)}<span>${escapeHtml(t('coord.kanbanEmpty'))}</span></div>`
                : items.map(renderCardHtml).join('')}
            </div>
          `;
        }).join('')}
      </div>
    `;
  }

  function renderCardHtml(r) {
    return `
      <article class="request-card ${priorityStripeClass(r.finalPriority)}" data-req-id="${r.id}">
        <div class="request-card-top">
          <span class="room-signage compact">${escapeHtml(r.buildingCode)} · ${escapeHtml(r.roomNumber)}</span>
          ${priorityBadge(r.finalPriority)}
        </div>
        <div style="font-weight:700;font-size:0.84rem;">${escapeHtml(pickLocalized(r.categoryName, r.categoryNameEn))}</div>
        <div class="request-desc">${escapeHtml(r.description)}</div>
        ${(r.openSimilarCount > 0 || r.recentClosedFaultCount > 0 || r.isStaleResolved) ? `
          <div style="display:flex;gap:5px;flex-wrap:wrap;">
            ${r.openSimilarCount > 0 ? `<span class="indicator-chip">${icon('alertTriangle', 11)}<span>${escapeHtml(t('coord.similarBadge', { n: r.openSimilarCount }))}</span></span>` : ''}
            ${r.recentClosedFaultCount > 0 ? `<span class="indicator-chip danger">${icon('repeat', 11)}<span>${escapeHtml(t('coord.recurrentBadge', { n: r.recentClosedFaultCount }))}</span></span>` : ''}
            ${r.isStaleResolved ? `<span class="indicator-chip danger">${icon('clock', 11)}<span>${escapeHtml(t('coord.staleBadge', { d: r.resolvedWorkingDaysElapsed }))}</span></span>` : ''}
          </div>
        ` : ''}
        <div class="request-meta">
          <span class="mono">${escapeHtml(r.ticketCode)}</span>
          <span class="meta-item">${icon('wrench', 12)}<span>${escapeHtml(r.assignedTeamName ? pickLocalized(r.assignedTeamName, r.assignedTeamNameEn) : t('common.unassigned'))}</span></span>
          <span class="meta-item num">${icon('clock', 12)}<span>${formatDateTime(r.createdAt)}</span></span>
        </div>
      </article>
    `;
  }

  function renderTableHtml() {
    return `
      <div class="card table-wrap" style="padding:0;">
        <table class="data-table">
          <thead>
            <tr>
              <th>${escapeHtml(t('coord.colTicket'))}</th>
              <th>${escapeHtml(t('detail.location'))}</th>
              <th>${escapeHtml(t('detail.category'))}</th>
              <th>${escapeHtml(t('coord.priority'))}</th>
              <th>${escapeHtml(t('coord.colStatus'))}</th>
              <th>${escapeHtml(t('coord.team'))}</th>
              <th>${escapeHtml(t('detail.reporter'))}</th>
              <th>${escapeHtml(t('coord.colTime'))}</th>
            </tr>
          </thead>
          <tbody>
            ${requests.map(r => `
              <tr class="clickable" data-req-id="${r.id}">
                <td class="mono nowrap">${escapeHtml(r.ticketCode)}</td>
                <td class="nowrap"><span class="room-signage compact">${escapeHtml(r.buildingCode)} · ${escapeHtml(r.roomNumber)}</span></td>
                <td>
                  <div style="font-weight:600;">${escapeHtml(pickLocalized(r.categoryName, r.categoryNameEn))}</div>
                  <div class="muted" style="font-size:0.78rem;max-width:220px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;">${escapeHtml(r.description)}</div>
                </td>
                <td class="nowrap">${priorityBadge(r.finalPriority)}</td>
                <td class="nowrap">${statusBadge(r.status)}</td>
                <td>${escapeHtml(r.assignedTeamName ? pickLocalized(r.assignedTeamName, r.assignedTeamNameEn) : '—')}</td>
                <td class="nowrap">${escapeHtml(r.reporterName)}</td>
                <td class="num nowrap">${formatDateTime(r.closedAt || r.updatedAt || r.createdAt)}</td>
              </tr>
            `).join('')}
          </tbody>
        </table>
      </div>
    `;
  }

  async function openCoordinatorDetail(id) {
    try {
      const req = await apiFetch(`/api/requests/${id}`);
      const sameRoomCandidates = requests.filter(r => r.id !== req.id && r.roomId === req.roomId && r.status !== 'Cancelled');

      let actionsHtml = '';

      if (req.status === 'Received') {
        actionsHtml = `
          <div class="detail-section tone-accent">
            <h4>${icon('target', 14)}<span>${escapeHtml(t('coord.assignTitle'))}</span></h4>
            <form id="assign-form">
              <div class="form-grid">
                <div class="field">
                  <label>${escapeHtml(t('coord.team'))} <span class="req-star">*</span></label>
                  <select id="a-team" class="select" required>
                    <option value="">${escapeHtml(t('coord.selectTeam'))}</option>
                    ${teams.map(tm => `<option value="${tm.id}">${escapeHtml(pickLocalized(tm.name, tm.nameEn))}</option>`).join('')}
                  </select>
                </div>
                <div class="field">
                  <label>${escapeHtml(t('coord.priority'))} <span class="req-star">*</span></label>
                  <select id="a-priority" class="select" required>
                    <option value="">${escapeHtml(t('coord.selectPriority'))}</option>
                    ${['Urgent', 'Routine', 'Scheduled'].map(p => `<option value="${p}">${escapeHtml(t(`priority.${p}`))}</option>`).join('')}
                  </select>
                </div>
                <div class="field">
                  <label>${escapeHtml(t('coord.technicianOpt'))}</label>
                  <select id="a-tech" class="select">
                    <option value="">${escapeHtml(t('coord.anyTechInTeam'))}</option>
                  </select>
                </div>
                <div class="field">
                  <label>${escapeHtml(t('coord.accessNote'))}</label>
                  <input id="a-access" class="input" value="${escapeHtml(req.accessNote || '')}" />
                </div>
              </div>
              <div class="field">
                <label>${escapeHtml(t('coord.reason'))} (${escapeHtml(t('common.optional'))})</label>
                <input id="a-note" class="input" />
              </div>
              <button type="submit" class="btn btn-primary btn-lg btn-block">${icon('check', 15)}<span>${escapeHtml(t('coord.assignBtn'))}</span></button>
            </form>
          </div>

          <div class="detail-section">
            <h4>${icon('helpCircle', 14)}<span>${escapeHtml(t('coord.requestInfoTitle'))}</span></h4>
            <form id="reqinfo-form">
              <div class="field">
                <textarea id="ri-question" class="textarea" required style="min-height:72px;"></textarea>
              </div>
              <button type="submit" class="btn btn-warning">${icon('send', 14)}<span>${escapeHtml(t('coord.requestInfoBtn'))}</span></button>
            </form>
          </div>

          ${renderCancelSectionHtml(sameRoomCandidates)}
        `;
      } else if (req.status === 'NeedsInformation') {
        actionsHtml = renderCancelSectionHtml(sameRoomCandidates);
      } else if (req.status === 'Assigned' || req.status === 'InProgress') {
        const currentTeam = teams.find(tm => tm.id === req.assignedTeamId);
        actionsHtml = `
          <div class="detail-section">
            <h4>${icon('repeat', 14)}<span>${escapeHtml(t('coord.reassignTitle'))}</span></h4>
            <form id="reassign-form">
              <div class="form-grid">
                <div class="field">
                  <label>${escapeHtml(t('coord.team'))} <span class="req-star">*</span></label>
                  <select id="ra-team" class="select" required>
                    ${teams.map(tm => `<option value="${tm.id}" ${tm.id === req.assignedTeamId ? 'selected' : ''}>${escapeHtml(pickLocalized(tm.name, tm.nameEn))}</option>`).join('')}
                  </select>
                </div>
                <div class="field">
                  <label>${escapeHtml(t('coord.priority'))} <span class="req-star">*</span></label>
                  <select id="ra-priority" class="select" required>
                    ${['Urgent', 'Routine', 'Scheduled'].map(p => `<option value="${p}" ${p === req.finalPriority ? 'selected' : ''}>${escapeHtml(t(`priority.${p}`))}</option>`).join('')}
                  </select>
                </div>
                <div class="field">
                  <label>${escapeHtml(t('coord.technicianOpt'))}</label>
                  <select id="ra-tech" class="select">
                    <option value="">${escapeHtml(t('coord.anyTechInTeam'))}</option>
                    ${(currentTeam?.technicians || []).map(tc => `<option value="${tc.id}" ${tc.id === req.assignedTechnicianId ? 'selected' : ''}>${escapeHtml(tc.fullName)}</option>`).join('')}
                  </select>
                </div>
                <div class="field">
                  <label>${escapeHtml(t('coord.accessNote'))}</label>
                  <input id="ra-access" class="input" value="${escapeHtml(req.accessNote || '')}" />
                </div>
              </div>
              <div class="field">
                <label>${escapeHtml(t('coord.reason'))} <span class="req-star">*</span></label>
                <input id="ra-reason" class="input" required />
              </div>
              <button type="submit" class="btn btn-primary">${icon('check', 14)}<span>${escapeHtml(t('coord.reassignBtn'))}</span></button>
            </form>
          </div>
        `;
      } else if (req.status === 'Resolved') {
        actionsHtml = `
          <div class="detail-section tone-success">
            <h4>${icon('checkCircle', 14)}<span>${escapeHtml(t('coord.verifyTitle'))}</span></h4>
            <div class="field">
              <label>${escapeHtml(t('coord.reason'))}</label>
              <textarea id="verify-note" class="textarea" style="min-height:72px;" placeholder="Ghi chú đóng phiếu (tùy chọn) hoặc lý do trả xử lý lại (bắt buộc ≥5 ký tự)..."></textarea>
            </div>
            <div class="action-row">
              <button id="btn-close-req" type="button" class="btn btn-success btn-lg" style="flex:1;">${icon('checkCircle', 15)}<span>${escapeHtml(t('coord.closeBtn'))}</span></button>
              <button id="btn-return-req" type="button" class="btn btn-warning btn-lg">${icon('rotateCcw', 15)}<span>${escapeHtml(t('coord.returnBtn'))}</span></button>
            </div>
          </div>
        `;
      }

      const conflictBannerSlot = `<div id="drawer-conflict-slot" class="hidden"></div>`;
      const body = openDrawer(
        req.ticketCode,
        `${req.buildingCode} · ${req.roomNumber} · ${formatDateTime(req.createdAt)}`,
        conflictBannerSlot + renderRequestOverviewHtml(req) + actionsHtml + renderAuditTimelineHtml(req.statusLogs)
      );

      const handleActionError = ex => {
        showToast(ex.message, 'error');
        if (ex.status === 409) {
          const slot = body.querySelector('#drawer-conflict-slot');
          if (slot) {
            slot.className = 'banner banner-warning';
            slot.innerHTML = `
              <div class="banner-title">${icon('alertTriangle', 15)}<span>${escapeHtml(ex.message)}</span></div>
              <button type="button" id="drawer-reload-btn" class="btn btn-warning btn-sm" style="margin-top:6px;">${icon('refresh', 13)}<span>${escapeHtml(t('common.reloadLatest'))}</span></button>
            `;
            slot.querySelector('#drawer-reload-btn')?.addEventListener('click', () => openCoordinatorDetail(req.id));
          }
        }
      };

      const wireTeamTechSelect = (teamSelId, techSelId) => {
        const teamSel = body.querySelector(`#${teamSelId}`);
        const techSel = body.querySelector(`#${techSelId}`);
        if (!teamSel || !techSel) return;
        teamSel.addEventListener('change', () => {
          const team = teams.find(tm => String(tm.id) === teamSel.value);
          techSel.innerHTML = `<option value="">${escapeHtml(t('coord.anyTechInTeam'))}</option>` +
            (team?.technicians || []).map(tc => `<option value="${tc.id}">${escapeHtml(tc.fullName)}</option>`).join('');
        });
      };

      wireTeamTechSelect('a-team', 'a-tech');
      wireTeamTechSelect('ra-team', 'ra-tech');

      body.querySelector('#assign-form')?.addEventListener('submit', async e => {
        e.preventDefault();
        try {
          await apiFetch(`/api/requests/${req.id}/assign`, {
            method: 'POST',
            body: {
              teamId: Number(body.querySelector('#a-team').value),
              priority: body.querySelector('#a-priority').value || null,
              technicianId: body.querySelector('#a-tech').value ? Number(body.querySelector('#a-tech').value) : null,
              accessNote: body.querySelector('#a-access').value.trim() || null,
              note: body.querySelector('#a-note').value.trim() || null,
              rowVersion: req.rowVersion
            }
          });
          showToast(t('coord.assignBtn'), 'success');
          await refreshData();
          openCoordinatorDetail(req.id);
        } catch (ex) { handleActionError(ex); }
      });

      body.querySelector('#reqinfo-form')?.addEventListener('submit', async e => {
        e.preventDefault();
        try {
          await apiFetch(`/api/requests/${req.id}/request-info`, {
            method: 'POST',
            body: { question: body.querySelector('#ri-question').value.trim(), rowVersion: req.rowVersion }
          });
          showToast(t('coord.requestInfoBtn'), 'success');
          await refreshData();
          openCoordinatorDetail(req.id);
        } catch (ex) { handleActionError(ex); }
      });

      body.querySelector('#cancel-form')?.addEventListener('submit', async e => {
        e.preventDefault();
        try {
          const dupVal = body.querySelector('#c-dup').value;
          await apiFetch(`/api/requests/${req.id}/cancel`, {
            method: 'POST',
            body: {
              reason: body.querySelector('#c-reason').value.trim(),
              duplicateOfRequestId: dupVal ? Number(dupVal) : null,
              rowVersion: req.rowVersion
            }
          });
          showToast(t('coord.cancelBtn'), 'success');
          await refreshData();
          openCoordinatorDetail(req.id);
        } catch (ex) { handleActionError(ex); }
      });

      body.querySelector('#reassign-form')?.addEventListener('submit', async e => {
        e.preventDefault();
        try {
          await apiFetch(`/api/requests/${req.id}/assignment`, {
            method: 'PUT',
            body: {
              teamId: Number(body.querySelector('#ra-team').value),
              priority: body.querySelector('#ra-priority').value,
              technicianId: body.querySelector('#ra-tech').value ? Number(body.querySelector('#ra-tech').value) : null,
              accessNote: body.querySelector('#ra-access').value.trim(),
              reason: body.querySelector('#ra-reason').value.trim(),
              rowVersion: req.rowVersion
            }
          });
          showToast(t('coord.reassignBtn'), 'success');
          await refreshData();
          openCoordinatorDetail(req.id);
        } catch (ex) { handleActionError(ex); }
      });

      body.querySelector('#btn-close-req')?.addEventListener('click', async () => {
        try {
          await apiFetch(`/api/requests/${req.id}/close`, {
            method: 'POST',
            body: { closureReason: body.querySelector('#verify-note').value.trim() || null, rowVersion: req.rowVersion }
          });
          showToast(t('coord.closeBtn'), 'success');
          await refreshData();
          openCoordinatorDetail(req.id);
        } catch (ex) { handleActionError(ex); }
      });

      body.querySelector('#btn-return-req')?.addEventListener('click', async () => {
        const reason = body.querySelector('#verify-note').value.trim();
        if (reason.length < 5) {
          showToast('Vui lòng nhập lý do trả xử lý lại (ít nhất 5 ký tự).', 'warning');
          return;
        }
        try {
          await apiFetch(`/api/requests/${req.id}/return`, {
            method: 'POST',
            body: { reason, rowVersion: req.rowVersion }
          });
          showToast(t('coord.returnBtn'), 'warning');
          await refreshData();
          openCoordinatorDetail(req.id);
        } catch (ex) { handleActionError(ex); }
      });
    } catch (ex) {
      showToast(ex.message, 'error');
      closeDrawer();
    }
  }

  function renderCancelSectionHtml(candidates) {
    return `
      <div class="detail-section tone-danger">
        <h4>${icon('ban', 14)}<span>${escapeHtml(t('coord.cancelTitle'))}</span></h4>
        <form id="cancel-form">
          <div class="field">
            <label>${escapeHtml(t('coord.duplicateOf'))}</label>
            <select id="c-dup" class="select">
              <option value="">${escapeHtml(t('coord.noDuplicateLink'))}</option>
              ${candidates.map(c => `<option value="${c.id}">${escapeHtml(c.ticketCode)} (${escapeHtml(c.status)}) — ${escapeHtml(c.description.slice(0, 40))}</option>`).join('')}
            </select>
          </div>
          <div class="field">
            <label>${escapeHtml(t('coord.reason'))} <span class="req-star">*</span></label>
            <input id="c-reason" class="input" required />
          </div>
          <button type="submit" class="btn btn-danger">${icon('ban', 14)}<span>${escapeHtml(t('coord.cancelBtn'))}</span></button>
        </form>
      </div>
    `;
  }

  await loadAll();

  return {
    onLiveUpdate: () => refreshData(),
    rerender: () => draw()
  };
}
