import { M86LoadingView } from './m86_loading.js';

// Bot chạy trên server, không có kết nối riêng để báo phần trăm tải.
export class NativeMatchLoadingView extends M86LoadingView {
    constructor(ui) {
        super(ui);
        this.root.dataset.testid = 'bb-native-match-loading';
    }

    update(state) {
        if (this.disposed) return;

        super.update(state);

        for (const player of state.flow.roster.filter(row => row.bot)) {
            const row = this.bars.get(player.accountId);
            if (!row) continue;

            row.progress.style.width = '0px';
            row.progress.removeAttribute('aria-valuenow');
            row.progress.hidden = true;
            row.label.textContent = 'Bot · Máy chủ điều khiển';

            if (row.ping) row.ping.textContent = '';
        }

        const error = state.play.error || state.flow.localLoad?.error
            || (state.play.render?.phase === 'error'
                ? state.play.render.message : '');

        if (error) {
            this.status.textContent = error;
            this.status.classList.add('m86-loading-error');
        }
    }

    dispose() {
        if (this.disposed) return;

        this.disposed = true;
        super.dispose();
    }
}

// Node có dispose tự chịu trách nhiệm dọn nội dung của nó.
export function releaseMatchArt(root) {
    if (!root) return;

    if (typeof root.dispose === 'function') {
        root.dispose();
        return;
    }

    for (const child of root.children || [])
        releaseMatchArt(child);
}