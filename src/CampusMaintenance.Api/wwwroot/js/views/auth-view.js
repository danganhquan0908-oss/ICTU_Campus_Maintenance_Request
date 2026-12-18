import { apiFetch, saveSession } from '../api.js?v=5';
import { t } from '../i18n.js?v=6';
import { icon, escapeHtml, showToast, setMobileNav } from '../ui-helpers.js?v=6';

function isStrongPassword(pw) {
  return pw.length >= 12
    && /[A-Z]/.test(pw)
    && /[a-z]/.test(pw)
    && /[0-9]/.test(pw)
    && /[^A-Za-z0-9]/.test(pw);
}

export async function renderAuthView(container, ctx) {
  setMobileNav([]);
  let activeTab = 'login';
  let ssoConfig = { enabled: false };
  let scannedRoom = null;

  const [ssoRes, qrRes] = await Promise.allSettled([
    apiFetch('/api/auth/microsoft/config'),
    ctx.pendingQrToken ? apiFetch(`/api/catalogs/rooms?qrToken=${encodeURIComponent(ctx.pendingQrToken)}`) : Promise.resolve(null)
  ]);

  if (ssoRes.status === 'fulfilled' && ssoRes.value) ssoConfig = ssoRes.value;
  if (qrRes.status === 'fulfilled' && Array.isArray(qrRes.value) && qrRes.value.length > 0) scannedRoom = qrRes.value[0];

  function draw() {
    container.innerHTML = `
      <div class="auth-center">
        <section class="card auth-card">
          ${scannedRoom ? `
            <div class="banner banner-info" style="display:flex;align-items:flex-start;gap:10px;margin-bottom:16px;">
              <span style="color:var(--accent);margin-top:2px;">${icon('qrCode', 18)}</span>
              <div style="min-width:0;">
                <div style="font-size:0.76rem;color:var(--accent);font-weight:700;">${escapeHtml(t('auth.qrScannedPrefix'))}</div>
                <div class="mono" style="font-size:1.05rem;font-weight:800;margin-top:2px;">${escapeHtml(scannedRoom.buildingCode)} · ${escapeHtml(scannedRoom.roomNumber)} <span class="muted" style="font-size:0.8rem;font-weight:600;">(${escapeHtml(t('common.floor'))} ${scannedRoom.floor})</span></div>
                <div class="muted" style="font-size:0.78rem;margin-top:2px;">${escapeHtml(t('auth.qrLoginHint'))}</div>
              </div>
            </div>
          ` : ''}

          <div class="auth-card-tabs">
            <div class="tabs" style="width:100%;">
              <button type="button" class="tab-btn ${activeTab === 'login' ? 'active' : ''}" style="flex:1;justify-content:center;" data-auth-tab="login">${icon('user', 14)}<span>${escapeHtml(t('auth.loginTab'))}</span></button>
              <button type="button" class="tab-btn ${activeTab === 'register' ? 'active' : ''}" style="flex:1;justify-content:center;" data-auth-tab="register">${icon('plus', 14)}<span>${escapeHtml(t('auth.registerTab'))}</span></button>
            </div>
          </div>

          ${activeTab === 'login' ? `
            <form id="login-form" novalidate>
              <div class="field">
                <label for="login-code">${escapeHtml(t('auth.accountCode'))}</label>
                <input id="login-code" class="input mono" autocomplete="username" required placeholder="VD: SV2026001 / COORD01 / TECH-ELEC-01" />
              </div>
              <div class="field">
                <label for="login-pass">${escapeHtml(t('auth.password'))}</label>
                <input id="login-pass" type="password" class="input" autocomplete="current-password" required />
              </div>
              <div id="auth-error" class="field-error hidden" style="margin-bottom:12px;"></div>
              <button type="submit" class="btn btn-primary btn-lg btn-block">${escapeHtml(t('auth.loginBtn'))}</button>
            </form>

            ${ssoConfig.enabled ? `
              <div style="margin-top:12px;">
                <a class="btn btn-outline btn-block" href="/api/auth/microsoft/login">${icon('shield', 15)}<span>${escapeHtml(t('auth.microsoftBtn'))}</span></a>
              </div>
            ` : ''}
          ` : `
            <form id="register-form" novalidate>
              <div class="field">
                <label for="reg-code">MSSV <span class="req-star">*</span></label>
                <input id="reg-code" class="input mono" required placeholder="VD: DTC255190015" />
                <div id="err-reg-code" class="field-error hidden"></div>
              </div>
              <div class="field">
                <label for="reg-name">${escapeHtml(t('auth.fullName'))} <span class="req-star">*</span></label>
                <input id="reg-name" class="input" required placeholder="VD: Nguyễn Văn A" />
                <div id="err-reg-name" class="field-error hidden"></div>
              </div>
              <div class="field">
                <label for="reg-email">${escapeHtml(t('auth.email'))} <span class="req-star">*</span></label>
                <input id="reg-email" type="email" class="input" required placeholder="VD: dtc255190015@ms.ictu.edu.vn" />
                <div id="err-reg-email" class="field-error hidden"></div>
              </div>
              <div class="field">
                <label for="reg-phone">${escapeHtml(t('auth.phone'))} (${escapeHtml(t('common.optional'))})</label>
                <input id="reg-phone" class="input" placeholder="VD: 09xxxxxxxx" />
              </div>
              <div class="field">
                <label for="reg-pass">${escapeHtml(t('auth.password'))} <span class="req-star">*</span></label>
                <input id="reg-pass" type="password" class="input" required />
                <div class="field-hint">${escapeHtml(t('auth.passwordHint'))}</div>
                <div id="err-reg-pass" class="field-error hidden"></div>
              </div>
              <div id="reg-error" class="field-error hidden" style="margin-bottom:12px;"></div>
              <button type="submit" class="btn btn-primary btn-lg btn-block">${escapeHtml(t('auth.registerBtn'))}</button>
            </form>
          `}
        </section>
      </div>
    `;

    container.querySelectorAll('[data-auth-tab]').forEach(btn => {
      btn.addEventListener('click', () => { activeTab = btn.getAttribute('data-auth-tab'); draw(); });
    });

    document.getElementById('login-form')?.addEventListener('submit', async e => {
      e.preventDefault();
      const err = document.getElementById('auth-error');
      const codeEl = document.getElementById('login-code');
      const passEl = document.getElementById('login-pass');
      err.classList.add('hidden');
      codeEl.classList.remove('error');
      passEl.classList.remove('error');

      const accountCode = codeEl.value.trim();
      const password = passEl.value;
      if (!accountCode) {
        codeEl.classList.add('error');
        codeEl.focus();
        err.textContent = t('auth.errMissingLoginCode');
        err.classList.remove('hidden');
        return;
      }
      if (!password) {
        passEl.classList.add('error');
        passEl.focus();
        err.textContent = t('auth.errMissingPassword');
        err.classList.remove('hidden');
        return;
      }

      try {
        const data = await apiFetch('/api/auth/login', {
          method: 'POST',
          body: { accountCode, password }
        });
        saveSession(data);
        showToast(`${t('auth.loginBtn')}: ${data.fullName}`, 'success');
        ctx.onAuthenticated(data);
      } catch (ex) {
        err.textContent = ex.message;
        err.classList.remove('hidden');
      }
    });

    const setFieldErr = (inputId, errId, msg) => {
      const inp = document.getElementById(inputId);
      const errEl = document.getElementById(errId);
      if (!inp || !errEl) return;
      if (msg) {
        inp.classList.add('error');
        errEl.textContent = msg;
        errEl.classList.remove('hidden');
      } else {
        inp.classList.remove('error');
        errEl.textContent = '';
        errEl.classList.add('hidden');
      }
    };

    ['reg-code', 'reg-name', 'reg-email', 'reg-pass'].forEach(id => {
      document.getElementById(id)?.addEventListener('input', () => setFieldErr(id, `err-${id}`, ''));
    });

    document.getElementById('register-form')?.addEventListener('submit', async e => {
      e.preventDefault();
      const err = document.getElementById('reg-error');
      err.classList.add('hidden');

      const accountCode = document.getElementById('reg-code').value.trim();
      const fullName = document.getElementById('reg-name').value.trim();
      const email = document.getElementById('reg-email').value.trim();
      const phone = document.getElementById('reg-phone').value.trim() || null;
      const password = document.getElementById('reg-pass').value;

      let firstInvalid = null;
      if (accountCode.length < 3) {
        setFieldErr('reg-code', 'err-reg-code', t('auth.errMissingMssv'));
        firstInvalid ||= 'reg-code';
      } else setFieldErr('reg-code', 'err-reg-code', '');

      if (fullName.length < 2) {
        setFieldErr('reg-name', 'err-reg-name', t('auth.errMissingFullName'));
        firstInvalid ||= 'reg-name';
      } else setFieldErr('reg-name', 'err-reg-name', '');

      if (!email || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
        setFieldErr('reg-email', 'err-reg-email', t('auth.errInvalidEmail'));
        firstInvalid ||= 'reg-email';
      } else setFieldErr('reg-email', 'err-reg-email', '');

      if (!isStrongPassword(password)) {
        setFieldErr('reg-pass', 'err-reg-pass', t('auth.errWeakPassword'));
        firstInvalid ||= 'reg-pass';
      } else setFieldErr('reg-pass', 'err-reg-pass', '');

      if (firstInvalid) {
        document.getElementById(firstInvalid)?.focus();
        return;
      }

      try {
        const data = await apiFetch('/api/auth/register', {
          method: 'POST',
          body: { accountCode, fullName, email, phone, password }
        });
        saveSession(data);
        showToast(data.fullName, 'success');
        ctx.onAuthenticated(data);
      } catch (ex) {
        err.textContent = ex.message;
        err.classList.remove('hidden');
      }
    });
  }

  draw();
}
