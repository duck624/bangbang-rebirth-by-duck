// BA-001: Change Password modal & validation in C# HTML5 override layer (client/www untouched).
import { element, actionButton } from './m8_ui_helpers.js';

const CONTROL_CHAR_RE = /[\u0000-\u001F\u007F-\u009F]/;

export function validateChangePasswordInputs(currentPassword, newPassword, confirmPassword) {
  const cur = typeof currentPassword === 'string' ? currentPassword : '';
  const next = typeof newPassword === 'string' ? newPassword : '';
  const confirm = typeof confirmPassword === 'string' ? confirmPassword : '';

  if (!cur || !next || !confirm) {
    const field = !cur ? 'current' : !next ? 'new' : 'confirm';
    return { field, code: 'missing_fields', message: 'Vui lòng nhập đầy đủ mật khẩu hiện tại, mật khẩu mới và ô nhập lại.' };
  }
  if (next.length < 8 || next.length > 128) {
    return { field: 'new', code: 'invalid_password_length', message: 'Mật khẩu mới phải dài từ 8 đến 128 ký tự.' };
  }
  if (!/\S/.test(next) || CONTROL_CHAR_RE.test(next)) {
    return { field: 'new', code: 'invalid_password_characters', message: 'Mật khẩu mới không được chỉ gồm khoảng trắng hoặc chứa ký tự điều khiển không hỗ trợ.' };
  }
  if (next !== confirm) {
    return { field: 'confirm', code: 'password_mismatch', message: 'Mật khẩu nhập lại không khớp với mật khẩu mới.' };
  }
  if (next === cur) {
    return { field: 'new', code: 'password_unchanged', message: 'Mật khẩu mới phải khác mật khẩu hiện tại.' };
  }
  return null;
}

export function passwordChangeBlockReason(phase) {
  if (phase === 'selecting' || phase === 'loading' || phase === 'scene') {
    return {
      code: 'in_match',
      message: 'Không thể đổi mật khẩu khi đang chọn tank, tải trận hoặc trong trận. Hãy hoàn tất hoặc rời trận rồi thử lại.'
    };
  }
  if (phase === 'room') {
    return {
      code: 'in_room',
      message: 'Hãy rời phòng về sảnh trước khi đổi mật khẩu.'
    };
  }
  return null;
}

export class ChangePasswordModal {
  constructor(ui) {
    this.ui = ui;
    this.busy = false;
    this.disposed = false;
    this.previousFocus = typeof document !== 'undefined' ? document.activeElement : null;

    this.shade = element('div', null, 'bb-pw-shade');
    this.dialog = element('form', null, 'bb-flow bb-pw-modal');
    this.dialog.setAttribute('role', 'dialog');
    this.dialog.setAttribute('aria-modal', 'true');
    this.dialog.setAttribute('aria-label', 'Đổi mật khẩu');
    this.dialog.noValidate = true;

    const header = element('div', null, 'bb-pw-header');
    const title = element('h2', 'Đổi mật khẩu');
    this.closeBtn = actionButton('×', () => this.tryClose(), { className: 'bb-button quiet bb-pw-close', testId: 'bb-pw-close' });
    this.closeBtn.type = 'button';
    this.closeBtn.setAttribute('aria-label', 'Đóng');
    header.append(title, this.closeBtn);

    const username = ui.state?.username || '';
    const accountLine = element('p', `Tài khoản: ${username}`, 'bb-pw-account');
    const policy = element('p',
      'Mật khẩu mới dài 8–128 ký tự, khác mật khẩu hiện tại, không chứa ký tự điều khiển và không chỉ gồm khoảng trắng. Khoảng trắng ở đầu/cuối sẽ được giữ nguyên nếu bạn nhập.',
      'bb-help bb-pw-policy');

    this.fields = {
      current: this.buildPasswordField('Mật khẩu hiện tại', 'current-password', 'bb-pw-current'),
      new: this.buildPasswordField('Mật khẩu mới', 'new-password', 'bb-pw-new'),
      confirm: this.buildPasswordField('Nhập lại mật khẩu mới', 'new-password', 'bb-pw-confirm')
    };

    this.alert = element('p', '', 'bb-message error bb-pw-alert');
    this.alert.setAttribute('role', 'alert');
    this.alert.hidden = true;

    const footer = element('div', null, 'bb-pw-footer');
    this.cancelBtn = actionButton('Hủy', () => this.tryClose(), { className: 'bb-button quiet', testId: 'bb-pw-cancel' });
    this.cancelBtn.type = 'button';
    this.submitBtn = actionButton('Xác nhận đổi mật khẩu', null, { className: 'bb-button primary', testId: 'bb-pw-submit' });
    this.submitBtn.type = 'submit';
    this.submitBtn.disabled = true;
    footer.append(this.cancelBtn, this.submitBtn);

    this.dialog.append(
      header,
      accountLine,
      policy,
      this.fields.current.group,
      this.fields.new.group,
      this.fields.confirm.group,
      this.alert,
      footer
    );
    this.shade.append(this.dialog);

    this.dialog.onsubmit = event => {
      event.preventDefault();
      this.submit();
    };
    this.onKeyDown = event => {
      if (event.key === 'Escape' && !this.busy) {
        event.preventDefault();
        this.dispose();
      }
    };
    if (typeof window !== 'undefined' && window.addEventListener) {
      window.addEventListener('keydown', this.onKeyDown);
    }

    if (ui.content) ui.content.inert = true;
    (ui.stage || ui.host).append(this.shade);
    this.fields.current.input.focus?.();
  }

  buildPasswordField(labelText, autocomplete, testId) {
    const group = element('div', null, 'bb-pw-field');
    const label = element('label', labelText, 'bb-pw-label');
    const wrap = element('div', null, 'bb-pw-input-wrap');
    const input = document.createElement('input');
    input.type = 'password';
    input.autocomplete = autocomplete;
    input.required = true;
    input.dataset.testid = testId;
    input.oninput = () => {
      this.clearFieldError(group);
      this.syncSubmitEnabled();
    };
    const eye = actionButton('Hiện', () => {
      const showing = input.type === 'text';
      input.type = showing ? 'password' : 'text';
      eye.textContent = showing ? 'Hiện' : 'Ẩn';
      eye.setAttribute('aria-pressed', String(!showing));
    }, { className: 'bb-button quiet bb-pw-eye', testId: `${testId}-toggle` });
    eye.type = 'button';
    eye.setAttribute('aria-pressed', 'false');
    const err = element('p', '', 'bb-message error bb-pw-field-error');
    err.hidden = true;
    wrap.append(input, eye);
    group.append(label, wrap, err);
    return { group, input, eye, err };
  }

  clearFieldError(group) {
    const err = group.querySelector?.('.bb-pw-field-error');
    if (err) { err.textContent = ''; err.hidden = true; }
  }

  clearAllErrors() {
    for (const f of Object.values(this.fields)) this.clearFieldError(f.group);
    this.alert.textContent = '';
    this.alert.hidden = true;
  }

  setFieldError(key, message) {
    const f = this.fields[key];
    if (!f) { this.setAlert(message); return; }
    f.err.textContent = message;
    f.err.hidden = false;
    f.input.focus?.();
  }

  setAlert(message) {
    this.alert.textContent = message;
    this.alert.hidden = !message;
  }

  clearInputs() {
    for (const f of Object.values(this.fields)) f.input.value = '';
    this.syncSubmitEnabled();
  }

  syncSubmitEnabled() {
    const ready = !this.busy
      && this.fields.current.input.value.length > 0
      && this.fields.new.input.value.length > 0
      && this.fields.confirm.input.value.length > 0;
    this.submitBtn.disabled = !ready;
  }

  setBusy(busy) {
    this.busy = busy;
    this.closeBtn.disabled = busy;
    this.cancelBtn.disabled = busy;
    for (const f of Object.values(this.fields)) {
      f.input.disabled = busy;
      f.eye.disabled = busy;
    }
    this.submitBtn.textContent = busy ? 'Đang xử lý…' : 'Xác nhận đổi mật khẩu';
    this.syncSubmitEnabled();
  }

  tryClose() {
    if (this.busy) return;
    this.dispose();
  }

  async submit() {
    if (this.busy || this.disposed) return;
    this.clearAllErrors();

    const blocked = passwordChangeBlockReason(this.ui.state?.play?.phase);
    if (blocked) {
      this.setAlert(blocked.message);
      return;
    }

    const currentPassword = this.fields.current.input.value;
    const newPassword = this.fields.new.input.value;
    const confirmPassword = this.fields.confirm.input.value;
    const validation = validateChangePasswordInputs(currentPassword, newPassword, confirmPassword);
    if (validation) {
      this.setFieldError(validation.field, validation.message);
      return;
    }

    this.setBusy(true);
    try {
      const result = await this.ui.client.changePassword(currentPassword, newPassword, confirmPassword);
      if (this.disposed) return;
      if (result.ok) {
        this.clearInputs();
        this.dispose(false);
        return;
      }

      if (result.status === 401) {
        this.clearInputs();
        this.dispose(false);
        this.ui.client.revokeLocalSession(result.error || 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại trước khi đổi mật khẩu.');
        return;
      }

      this.setBusy(false);
      if (result.status === 400) {
        if (result.code === 'invalid_current_password') {
          this.fields.current.input.value = '';
          this.syncSubmitEnabled();
          this.setFieldError('current', result.error || 'Mật khẩu hiện tại không đúng. Vui lòng kiểm tra lại.');
        } else if (result.code === 'password_mismatch') {
          this.setFieldError('confirm', result.error);
        } else if (result.code === 'invalid_password_length' || result.code === 'invalid_password_characters' || result.code === 'password_unchanged') {
          this.setFieldError('new', result.error);
        } else {
          this.setAlert(result.error || 'Thông tin đổi mật khẩu chưa hợp lệ.');
        }
        return;
      }

      if (result.status === 409) {
        this.setAlert(result.error || 'Hãy rời phòng hoặc hoàn tất trận trước khi đổi mật khẩu.');
        return;
      }

      if (result.status === 429) {
        const waitText = result.retryAfter ? ` Vui lòng chờ ${result.retryAfter} giây rồi thử lại.` : ' Vui lòng chờ một lát rồi thử lại.';
        this.setAlert(`Bạn thao tác quá nhiều lần.${waitText}`);
        return;
      }

      if (result.networkError) {
        this.clearInputs();
        this.setAlert('Mất kết nối hoặc chưa nhận được phản hồi từ máy chủ. Mật khẩu có thể đã hoặc chưa được thay đổi. Vui lòng kiểm tra mạng rồi thử đăng nhập lại (thử mật khẩu mới trước; nếu không được hãy dùng mật khẩu cũ).');
        return;
      }

      this.setAlert(result.error || 'Hệ thống đang bận hoặc gặp sự cố tạm thời. Mật khẩu chưa được thay đổi, vui lòng thử lại sau.');
    } catch {
      if (this.disposed) return;
      this.setBusy(false);
      this.clearInputs();
      this.setAlert('Mất kết nối hoặc chưa nhận được phản hồi từ máy chủ. Mật khẩu có thể đã hoặc chưa được thay đổi. Vui lòng kiểm tra mạng rồi thử đăng nhập lại (thử mật khẩu mới trước; nếu không được hãy dùng mật khẩu cũ).');
    }
  }

  dispose(restoreFocus = true) {
    if (this.disposed) return;
    this.disposed = true;
    this.clearInputs();
    if (typeof window !== 'undefined' && window.removeEventListener) {
      window.removeEventListener('keydown', this.onKeyDown);
    }
    this.shade.remove();
    if (this.ui.content) this.ui.content.inert = false;
    if (this.ui.changePasswordModal === this) this.ui.changePasswordModal = null;
    if (restoreFocus && this.previousFocus?.focus) this.previousFocus.focus();
  }
}
