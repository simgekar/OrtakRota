// Yanımıza Alınacaklar: ortak kontrol listesi, anlık işaretleme (SignalR),
// yerinde düzenleme, hazır öneriler ve ilerleme çubuğu
(function () {
    const app = document.getElementById('checklistApp');
    if (!app) {
        return;
    }

    const tripId = app.dataset.tripId;
    const canEdit = app.dataset.canEdit === 'true';
    const currentUserId = app.dataset.userId;

    const pageErrorEl = document.getElementById('pageError');
    const todoList = document.getElementById('todoList');
    const doneList = document.getElementById('doneList');
    const todoEmpty = document.getElementById('todoEmpty');
    const doneEmpty = document.getElementById('doneEmpty');
    const clearDoneBtn = document.getElementById('clearDoneBtn');

    // Sık unutulan şeyler: listede olmayanlar tek tıkla eklenebilir
    const suggestions = ['Pasaport / kimlik', 'Şarj aleti', 'Powerbank', 'Diş fırçası', 'İlaçlar',
        'Güneş kremi', 'Yağmurluk', 'Rahat ayakkabı', 'Nakit para', 'Biletler'];

    let items = [];          // API: /api/trips/{id}/checklist
    let busy = false;        // bir istek sürerken gelen yenilemeleri ertele
    let flashIds = new Set(); // başkasının değiştirdiği maddeler kısa süre vurgulanır

    // --- Yardımcılar ---
    function escapeHtml(text) {
        const div = document.createElement('div');
        div.textContent = text ?? '';
        return div.innerHTML;
    }

    function showPageError(message) {
        pageErrorEl.textContent = message;
        pageErrorEl.classList.remove('d-none');
        setTimeout(() => pageErrorEl.classList.add('d-none'), 5000);
    }

    async function api(url, options = {}) {
        const response = await fetch(url, {
            ...options,
            headers: { 'Content-Type': 'application/json', Accept: 'application/json', ...(options.headers || {}) }
        });
        if (!response.ok) {
            let message = 'İşlem başarısız oldu (' + response.status + ').';
            if (response.status === 400) {
                const problem = await response.json().catch(() => null);
                const messages = Object.values(problem?.errors || {}).flat();
                if (messages.length) {
                    message = messages.join(' ');
                }
            } else if (response.status === 403) {
                message = 'Bu işlem için yetkin yok.';
            } else if (response.status === 404) {
                message = 'Madde bulunamadı; başka biri silmiş olabilir.';
            }
            throw new Error(message);
        }
        return response.status === 204 ? null : response.json();
    }

    // --- Çizim ---
    function createItem(item) {
        const li = document.createElement('li');
        li.className = 'list-group-item px-0 d-flex align-items-center gap-2 check-item' + (item.isDone ? ' is-done' : '');
        if (flashIds.has(item.id)) {
            li.classList.add('flash');
        }
        li.dataset.id = item.id;

        const checkedBy = item.isDone && item.checkedByName
            ? `<div class="small text-muted"><i class="bi bi-check2 me-1"></i>${escapeHtml(item.checkedById === currentUserId ? 'Sen' : item.checkedByName)} hazırladı</div>`
            : '';

        li.innerHTML = `
            <input class="form-check-input m-0 flex-shrink-0" type="checkbox" ${item.isDone ? 'checked' : ''} ${canEdit ? '' : 'disabled'}
                   aria-label="${escapeHtml(item.text)} hazır" />
            <div class="flex-grow-1">
                <div class="item-text" ${canEdit ? 'title="Düzenlemek için çift tıkla"' : ''}>${escapeHtml(item.text)}</div>
                ${checkedBy}
            </div>
            ${canEdit ? '<button type="button" class="btn btn-sm btn-outline-danger py-0 px-1" data-action="delete" title="Sil"><i class="bi bi-x-lg"></i></button>' : ''}`;

        if (canEdit) {
            li.querySelector('input').addEventListener('change', event => toggle(item, event.target.checked));
            li.querySelector('[data-action="delete"]').addEventListener('click', () => removeItem(item));
            const textEl = li.querySelector('.item-text');
            textEl.addEventListener('dblclick', () => startEdit(item, textEl));
        }
        return li;
    }

    function render() {
        const todo = items.filter(i => !i.isDone);
        const done = items.filter(i => i.isDone);

        todoList.innerHTML = '';
        todo.forEach(i => todoList.appendChild(createItem(i)));
        doneList.innerHTML = '';
        done.forEach(i => doneList.appendChild(createItem(i)));

        document.getElementById('todoCount').textContent = `(${todo.length})`;
        document.getElementById('doneCount').textContent = `(${done.length})`;
        todoEmpty.classList.toggle('d-none', todo.length > 0);
        todoEmpty.innerHTML = items.length === 0
            ? (canEdit ? 'Liste boş. Yukarıdan ilk maddeyi ekle ya da önerilerden birine tıkla.' : 'Liste henüz boş.')
            : '<i class="bi bi-emoji-smile me-1"></i>Her şey hazır, yola çıkabilirsiniz!';
        doneEmpty.classList.toggle('d-none', done.length > 0);
        clearDoneBtn?.classList.toggle('d-none', done.length === 0);

        // İlerleme
        const percent = items.length ? Math.round(done.length * 100 / items.length) : 0;
        document.getElementById('progressBar').style.width = percent + '%';
        document.getElementById('progressText').textContent = items.length
            ? `${items.length} maddeden ${done.length} tanesi hazır`
            : 'Listede henüz madde yok';
        document.getElementById('progressPercent').textContent = items.length ? `%${percent}` : '';

        renderSuggestions();

        // Vurgu kısa süre sonra kaybolsun
        if (flashIds.size) {
            setTimeout(() => {
                document.querySelectorAll('.check-item.flash').forEach(el => el.classList.remove('flash'));
            }, 1200);
            flashIds = new Set();
        }
    }

    function renderSuggestions() {
        const box = document.getElementById('suggestions');
        if (!box) {
            return;
        }
        const existing = new Set(items.map(i => i.text.toLocaleLowerCase('tr-TR')));
        const left = suggestions.filter(s => !existing.has(s.toLocaleLowerCase('tr-TR')));
        box.innerHTML = left.length ? '<span class="small text-muted me-1 align-self-center">Öneriler:</span>' : '';
        left.forEach(text => {
            const chip = document.createElement('button');
            chip.type = 'button';
            chip.className = 'btn btn-sm btn-outline-secondary suggestion-chip py-0';
            chip.innerHTML = `<i class="bi bi-plus"></i>${escapeHtml(text)}`;
            chip.addEventListener('click', () => addItem(text));
            box.appendChild(chip);
        });
    }

    async function load() {
        try {
            const result = await api(`/api/trips/${tripId}/checklist`);
            items = result.items;
            render();
        } catch (error) {
            showPageError('Liste yüklenemedi: ' + error.message);
        }
    }

    // Bir isteği çalıştırır, hata olursa gösterir, sonunda listeyi sunucudan yeniler
    async function run(task) {
        busy = true;
        try {
            await task();
        } catch (error) {
            showPageError(error.message);
        } finally {
            busy = false;
            await load();
        }
    }

    // --- İşlemler ---
    async function addItem(text) {
        const addError = document.getElementById('addError');
        addError.classList.add('d-none');
        text = text.trim();
        if (text.length < 2) {
            addError.textContent = 'Madde en az 2 karakter olmalı.';
            addError.classList.remove('d-none');
            return false;
        }
        busy = true;
        try {
            await api(`/api/trips/${tripId}/checklist`, { method: 'POST', body: JSON.stringify({ text }) });
            return true;
        } catch (error) {
            addError.textContent = error.message;
            addError.classList.remove('d-none');
            return false;
        } finally {
            busy = false;
            await load();
        }
    }

    async function toggle(item, isDone) {
        // Ekranda hemen güncelle; sunucu reddederse load() eski haline döndürür
        item.isDone = isDone;
        item.checkedById = isDone ? currentUserId : null;
        item.checkedByName = isDone ? 'Sen' : null;
        render();
        await run(() => api(`/api/checklist/${item.id}/done`, { method: 'PUT', body: JSON.stringify({ isDone }) }));
    }

    async function removeItem(item) {
        if (!confirm(`"${item.text}" listeden silinsin mi?`)) {
            return;
        }
        await run(() => api(`/api/checklist/${item.id}`, { method: 'DELETE' }));
    }

    // Çift tıklayınca metin yerinde düzenlenir: Enter kaydeder, Esc vazgeçer
    function startEdit(item, textEl) {
        busy = true;
        textEl.contentEditable = 'true';
        textEl.focus();
        document.getSelection().selectAllChildren(textEl);

        let finished = false;
        async function finish(save) {
            if (finished) {
                return;
            }
            finished = true;
            textEl.contentEditable = 'false';
            const text = textEl.textContent.trim();
            if (save && text && text !== item.text) {
                await run(() => api(`/api/checklist/${item.id}`, { method: 'PUT', body: JSON.stringify({ text }) }));
            } else {
                busy = false;
                render();
            }
        }

        textEl.addEventListener('keydown', event => {
            if (event.key === 'Enter') {
                event.preventDefault();
                finish(true);
            } else if (event.key === 'Escape') {
                finish(false);
            }
        });
        textEl.addEventListener('blur', () => finish(true), { once: true });
    }

    if (canEdit) {
        const input = document.getElementById('newItemText');
        document.getElementById('addForm').addEventListener('submit', async event => {
            event.preventDefault();
            if (await addItem(input.value)) {
                input.value = '';
            }
            input.focus();
        });

        clearDoneBtn.addEventListener('click', async () => {
            const count = items.filter(i => i.isDone).length;
            if (!confirm(`Hazır olan ${count} madde listeden kaldırılsın mı?`)) {
                return;
            }
            await run(() => api(`/api/trips/${tripId}/checklist/done`, { method: 'DELETE' }));
        });
    }

    // --- Anlık güncelleme (SignalR) ---
    const liveStatus = document.getElementById('liveStatus');
    const toastArea = document.getElementById('liveToasts');
    const statusStyles = {
        connected: { css: 'bg-success', text: 'Canlı' },
        reconnecting: { css: 'bg-warning text-dark', text: 'Yeniden bağlanıyor…' },
        disconnected: { css: 'bg-secondary', text: 'Çevrimdışı' }
    };

    function setLiveStatus(state) {
        const style = statusStyles[state];
        liveStatus.className = `badge ${style.css} align-middle fs-6 fw-normal ms-1`;
        liveStatus.querySelector('span').textContent = style.text;
    }

    function showToast(message) {
        const toast = document.createElement('div');
        toast.className = 'alert alert-info shadow-sm py-2 px-3 mb-0 small';
        toast.textContent = message;
        toastArea.appendChild(toast);
        setTimeout(() => toast.remove(), 4500);
    }

    async function reloadAndFlash() {
        if (busy) {
            return;
        }
        const before = new Map(items.map(i => [i.id, `${i.text}|${i.isDone}`]));
        const result = await api(`/api/trips/${tripId}/checklist`).catch(() => null);
        if (!result) {
            return;
        }
        // Yeni ya da değişen maddeleri vurgula
        flashIds = new Set(result.items.filter(i => before.get(i.id) !== `${i.text}|${i.isDone}`).map(i => i.id));
        items = result.items;
        render();
    }

    function startLiveUpdates() {
        if (typeof signalR === 'undefined') {
            setLiveStatus('disconnected');
            return;
        }

        const connection = new signalR.HubConnectionBuilder()
            .withUrl('/hubs/trip')
            .withAutomaticReconnect()
            .build();

        connection.on('ChecklistChanged', event => {
            if (event.userId !== currentUserId) {
                showToast(`${event.userName} ${event.message}.`);
                reloadAndFlash();
            }
        });

        async function joinTrip() {
            const joined = await connection.invoke('JoinTrip', Number(tripId));
            setLiveStatus(joined ? 'connected' : 'disconnected');
        }

        connection.onreconnecting(() => setLiveStatus('reconnecting'));
        connection.onreconnected(async () => {
            await joinTrip();
            load();
        });
        connection.onclose(() => {
            setLiveStatus('disconnected');
            setTimeout(connect, 10000);
        });

        async function connect() {
            try {
                await connection.start();
                await joinTrip();
            } catch {
                setLiveStatus('disconnected');
                setTimeout(connect, 10000);
            }
        }

        connect();
    }

    load();
    startLiveUpdates();
})();
