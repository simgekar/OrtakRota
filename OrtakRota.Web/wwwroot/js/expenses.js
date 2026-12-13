// Bütçe: ortak harcamalar, hesap makinesi tuş takımı ile tutar girişi,
// eşit ya da kişi kişi bölüşüm, borç özeti ve anlık güncelleme (SignalR)
(function () {
    const app = document.getElementById('budgetApp');
    if (!app) {
        return;
    }

    const tripId = app.dataset.tripId;
    const canEdit = app.dataset.canEdit === 'true';
    const currentUserId = app.dataset.userId;
    const defaultDate = app.dataset.defaultDate;
    const members = JSON.parse(document.getElementById('membersData').textContent);

    const pageErrorEl = document.getElementById('pageError');
    const expenseList = document.getElementById('expenseList');
    const expenseEmpty = document.getElementById('expenseEmpty');

    let expenses = [];   // API: /api/trips/{id}/expenses
    let summary = null;  // API: /api/trips/{id}/expenses/summary

    // --- Yardımcılar ---
    const moneyFormat = new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

    function formatMoney(amount) {
        return moneyFormat.format(amount) + ' ₺';
    }

    // Kuruş cinsinden tam sayıya çevirir (ondalık hatalarından kaçınmak için tüm hesaplar kuruşla yapılır)
    function toCents(amount) {
        return Math.round(amount * 100);
    }

    function formatDate(isoDate) {
        const [y, m, d] = isoDate.split('-').map(Number);
        return new Date(y, m - 1, d).toLocaleDateString('tr-TR', { day: 'numeric', month: 'long', weekday: 'short' });
    }

    function escapeHtml(text) {
        const div = document.createElement('div');
        div.textContent = text ?? '';
        return div.innerHTML;
    }

    function showPageError(message) {
        pageErrorEl.textContent = message;
        pageErrorEl.classList.remove('d-none');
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
                message = 'Kayıt bulunamadı; başka biri silmiş olabilir.';
            }
            throw new Error(message);
        }
        return response.status === 204 ? null : response.json();
    }

    // --- Liste ve özet ---
    function createExpenseCard(expense) {
        const card = document.createElement('div');
        card.className = 'card border-0 shadow-sm expense-card';
        const splitLabel = expense.splitMode === 'equal'
            ? `${expense.shares.length} kişiye eşit`
            : 'Kişi kişi';
        const chips = expense.shares
            .map(s => `<span class="badge rounded-pill text-bg-light border share-chip">${escapeHtml(s.fullName)} · ${formatMoney(s.shareAmount)}</span>`)
            .join(' ');

        card.innerHTML = `
            <div class="card-body py-2">
                <div class="d-flex justify-content-between align-items-start gap-2">
                    <div>
                        <div class="fw-bold">${escapeHtml(expense.description)}</div>
                        <div class="small text-muted">
                            <i class="bi bi-calendar3 me-1"></i>${formatDate(expense.date)}
                            · <i class="bi bi-person me-1"></i>${escapeHtml(expense.paidByName)} ödedi
                            · ${splitLabel}
                        </div>
                    </div>
                    <div class="text-end">
                        <div class="amount">${formatMoney(expense.amount)}</div>
                        ${expense.canEdit ? `
                        <div class="btn-group btn-group-sm mt-1">
                            <button type="button" class="btn btn-outline-secondary py-0" data-action="edit" title="Düzenle"><i class="bi bi-pencil"></i></button>
                            <button type="button" class="btn btn-outline-danger py-0" data-action="delete" title="Sil"><i class="bi bi-trash"></i></button>
                        </div>` : ''}
                    </div>
                </div>
                <div class="d-flex flex-wrap gap-1 mt-2">${chips}</div>
            </div>`;

        if (expense.canEdit) {
            card.querySelector('[data-action="edit"]').addEventListener('click', () => openForm(expense));
            card.querySelector('[data-action="delete"]').addEventListener('click', () => deleteExpense(expense));
        }
        return card;
    }

    function renderList() {
        expenseList.innerHTML = '';
        expenses.forEach(e => expenseList.appendChild(createExpenseCard(e)));
        expenseEmpty.classList.toggle('d-none', expenses.length > 0);
    }

    function renderSummary() {
        const total = summary.totalAmount;
        document.getElementById('statTotal').textContent = formatMoney(total);
        document.getElementById('statCount').textContent = `${summary.expenseCount} harcama`;
        document.getElementById('statAverage').textContent =
            formatMoney(members.length ? total / members.length : 0);

        const mine = summary.members.find(m => m.userId === currentUserId);
        const mineEl = document.getElementById('statMine');
        const mineText = document.getElementById('statMineText');
        const myBalance = mine ? mine.balance : 0;
        mineEl.textContent = formatMoney(Math.abs(myBalance));
        mineEl.className = 'stat-value ' + (myBalance > 0 ? 'balance-positive' : myBalance < 0 ? 'balance-negative' : '');
        mineText.textContent = myBalance > 0 ? 'alacaklısın' : myBalance < 0 ? 'borçlusun' : 'hesabın kapalı';

        document.getElementById('balanceRows').innerHTML = summary.members.map(m => {
            const css = m.balance > 0 ? 'balance-positive' : m.balance < 0 ? 'balance-negative' : 'text-muted';
            const sign = m.balance > 0 ? '+' : m.balance < 0 ? '−' : '';
            const me = m.userId === currentUserId ? ' <span class="badge text-bg-light border">sen</span>' : '';
            return `<tr>
                        <td>${escapeHtml(m.fullName)}${me}</td>
                        <td class="text-end small">${formatMoney(m.paid)}</td>
                        <td class="text-end small">${formatMoney(m.owed)}</td>
                        <td class="text-end fw-bold ${css}">${sign}${formatMoney(Math.abs(m.balance))}</td>
                    </tr>`;
        }).join('');

        const settlementList = document.getElementById('settlementList');
        settlementList.innerHTML = summary.settlements.map(s => `
            <li class="list-group-item px-0 d-flex justify-content-between align-items-center">
                <span>
                    <strong>${escapeHtml(s.fromName)}</strong>
                    <i class="bi bi-arrow-right mx-1 text-muted"></i>
                    <strong>${escapeHtml(s.toName)}</strong>
                </span>
                <span class="fw-bold">${formatMoney(s.amount)}</span>
            </li>`).join('');
        document.getElementById('settlementEmpty').classList.toggle('d-none', summary.settlements.length > 0);
    }

    async function load() {
        pageErrorEl.classList.add('d-none');
        try {
            [expenses, summary] = await Promise.all([
                api(`/api/trips/${tripId}/expenses`),
                api(`/api/trips/${tripId}/expenses/summary`)
            ]);
            renderList();
            renderSummary();
        } catch (error) {
            showPageError('Bütçe yüklenemedi: ' + error.message);
        }
    }

    async function deleteExpense(expense) {
        if (!confirm(`"${expense.description}" (${formatMoney(expense.amount)}) silinsin mi?`)) {
            return;
        }
        try {
            await api(`/api/expenses/${expense.id}`, { method: 'DELETE' });
        } catch (error) {
            showPageError(error.message);
        }
        await load();
    }

    // --- Hesap makinesi ---
    // İfade yalnızca rakam, virgül ve + − × ÷ içerir. eval kullanılmaz:
    // önce sayılara ve işaretlere ayrılır, sonra çarpma/bölme toplama/çıkarmadan önce yapılır.
    const calc = {
        expression: '',
        displayEl: document.getElementById('calcDisplay'),
        expressionEl: document.getElementById('calcExpression'),
        resultEl: document.getElementById('calcResult')
    };
    const operatorSymbols = { '+': '+', '-': '−', '*': '×', '/': '÷' };

    function isOperator(ch) {
        return ch in operatorSymbols;
    }

    // "12,5+3*2" → { value: 18.5 } ya da { error: '...' }
    function evaluate(expression) {
        if (!expression) {
            return { value: 0 };
        }
        const tokens = expression.match(/\d+(?:,\d*)?|,\d+|[+\-*/]/g) || [];
        if (tokens.join('') !== expression) {
            return { error: 'Geçersiz ifade' };
        }
        // Sondaki işaret yok sayılır (kullanıcı henüz yazıyor olabilir)
        if (isOperator(tokens[tokens.length - 1])) {
            tokens.pop();
        }
        if (tokens.length === 0) {
            return { value: 0 };
        }

        // Önce × ve ÷
        const terms = [Number(tokens[0].replace(',', '.'))];
        const ops = [];
        for (let i = 1; i < tokens.length; i += 2) {
            const op = tokens[i];
            const number = Number(tokens[i + 1].replace(',', '.'));
            if (op === '*') {
                terms[terms.length - 1] *= number;
            } else if (op === '/') {
                if (number === 0) {
                    return { error: 'Sıfıra bölünemez' };
                }
                terms[terms.length - 1] /= number;
            } else {
                ops.push(op);
                terms.push(number);
            }
        }
        // Sonra + ve −
        let value = terms[0];
        ops.forEach((op, i) => {
            value = op === '+' ? value + terms[i + 1] : value - terms[i + 1];
        });
        return { value: Math.round(value * 100) / 100 };
    }

    function currentAmount() {
        const result = evaluate(calc.expression);
        return result.error ? null : result.value;
    }

    function renderCalc() {
        calc.expressionEl.textContent = calc.expression
            .split('')
            .map(ch => isOperator(ch) ? ` ${operatorSymbols[ch]} ` : ch)
            .join('');

        const result = evaluate(calc.expression);
        calc.resultEl.classList.toggle('is-error', Boolean(result.error));
        if (result.error) {
            calc.resultEl.textContent = result.error;
        } else if (result.value < 0) {
            calc.resultEl.classList.add('is-error');
            calc.resultEl.textContent = 'Tutar eksi olamaz';
        } else if (result.value > 1000000) {
            calc.resultEl.classList.add('is-error');
            calc.resultEl.textContent = 'En fazla 1.000.000 ₺ girilebilir';
        } else {
            calc.resultEl.textContent = formatMoney(result.value);
        }
        renderShares();
    }

    function pressKey(key) {
        let expr = calc.expression;
        const last = expr.slice(-1);
        // Şu an yazılan sayı (son işaretten sonraki kısım)
        const currentNumber = expr.split(/[+\-*/]/).pop();

        if (key === 'C') {
            expr = '';
        } else if (key === 'back') {
            expr = expr.slice(0, -1);
        } else if (key === '=') {
            const result = evaluate(expr);
            if (!result.error && result.value >= 0) {
                expr = result.value === 0 ? '' : String(result.value).replace('.', ',');
            }
        } else if (isOperator(key)) {
            if (expr === '' || last === ',') {
                return;                       // işaretle başlanamaz
            }
            expr = isOperator(last) ? expr.slice(0, -1) + key : expr + key;   // işaret değiştirme
        } else if (key === ',') {
            if (currentNumber.includes(',')) {
                return;                       // bir sayıda tek virgül
            }
            expr += (currentNumber === '' ? '0,' : ',');
        } else {
            // Rakam ya da 00: virgülden sonra en fazla 2 basamak, sayı en fazla 9 basamak
            const decimals = currentNumber.includes(',') ? currentNumber.split(',')[1].length : -1;
            if (decimals >= 2 || currentNumber.replace(',', '').length >= 9) {
                return;
            }
            if (key === '00' && (currentNumber === '' || decimals === 1)) {
                key = '0';
            }
            // Baştaki gereksiz sıfırı at: "0" + "5" → "5"
            if (currentNumber === '0') {
                expr = expr.slice(0, -1);
            }
            expr += key;
        }

        calc.expression = expr;
        renderCalc();
    }

    if (canEdit) {
        document.getElementById('calcKeys').addEventListener('click', event => {
            const button = event.target.closest('[data-key]');
            if (button) {
                pressKey(button.dataset.key);
            }
        });

        // Klavyeyle de kullanılabilir (tutar kutusu seçiliyken)
        const keyMap = { Enter: '=', '=': '=', Backspace: 'back', Escape: 'C', Delete: 'C', '.': ',', ',': ',', x: '*', X: '*' };
        calc.displayEl.addEventListener('keydown', event => {
            let key = keyMap[event.key] ?? event.key;
            if (/^\d$/.test(key) || isOperator(key) || ['=', 'back', 'C', ','].includes(key)) {
                event.preventDefault();
                if (key === 'C' && event.key === 'Escape' && calc.expression === '') {
                    return;   // boşken Esc pencereyi kapatsın
                }
                pressKey(key);
            }
        });
    }

    // --- Bölüşüm ---
    const shareRows = document.getElementById('shareRows');
    const shareInfo = document.getElementById('shareInfo');
    let splitMode = 'equal';
    let participantIds = new Set();      // eşit bölüşümde seçili kişiler
    let customAmounts = {};              // kişi kişi bölüşümde girilen tutarlar (metin)

    // Sunucudaki ExpenseCalculator.SplitEqually ile aynı kural: artan kuruşlar listenin başındakilere
    function splitEqually(cents, ids) {
        const base = Math.floor(cents / ids.length);
        const remainder = cents % ids.length;
        const result = {};
        ids.forEach((id, i) => { result[id] = base + (i < remainder ? 1 : 0); });
        return result;
    }

    function parseMoney(text) {
        const cleaned = String(text ?? '').trim().replace(/\s/g, '').replace(',', '.');
        if (cleaned === '') {
            return 0;
        }
        return /^\d+(\.\d{0,2})?$/.test(cleaned) ? Number(cleaned) : NaN;
    }

    function renderShares() {
        if (!canEdit) {
            return;
        }
        const amountCents = toCents(currentAmount() ?? 0);

        if (splitMode === 'equal') {
            const ids = members.map(m => m.userId).filter(id => participantIds.has(id));
            const split = ids.length ? splitEqually(amountCents, ids) : {};
            shareRows.innerHTML = members.map(m => `
                <label class="d-flex align-items-center gap-2 border rounded px-2 py-1">
                    <input type="checkbox" class="form-check-input m-0" data-user-id="${m.userId}" ${participantIds.has(m.userId) ? 'checked' : ''} />
                    <span class="flex-grow-1">${escapeHtml(m.fullName)}</span>
                    <span class="small ${participantIds.has(m.userId) ? 'fw-bold' : 'text-muted'}">
                        ${participantIds.has(m.userId) ? formatMoney((split[m.userId] ?? 0) / 100) : '—'}
                    </span>
                </label>`).join('');
            shareRows.querySelectorAll('input[type="checkbox"]').forEach(box => {
                box.addEventListener('change', () => {
                    box.checked ? participantIds.add(box.dataset.userId) : participantIds.delete(box.dataset.userId);
                    renderShares();
                });
            });
            shareInfo.className = 'small mt-2 text-muted';
            shareInfo.textContent = ids.length
                ? `${ids.length} kişiye bölünüyor · kişi başı yaklaşık ${formatMoney(amountCents / ids.length / 100)}`
                : 'Harcamayı paylaşacak en az bir kişi seç.';
        } else {
            // Kutular yeniden çizilmeden önce odaktaki kutuyu hatırla
            const focusedId = document.activeElement?.dataset?.shareFor;
            shareRows.innerHTML = members.map(m => `
                <div class="d-flex align-items-center gap-2">
                    <span class="flex-grow-1">${escapeHtml(m.fullName)}</span>
                    <div class="input-group input-group-sm" style="max-width: 150px;">
                        <input type="text" inputmode="decimal" class="form-control text-end" placeholder="0,00"
                               data-share-for="${m.userId}" value="${escapeHtml(customAmounts[m.userId] ?? '')}" aria-label="${escapeHtml(m.fullName)} payı" />
                        <span class="input-group-text">₺</span>
                    </div>
                </div>`).join('');
            shareRows.querySelectorAll('[data-share-for]').forEach(input => {
                input.addEventListener('input', () => {
                    customAmounts[input.dataset.shareFor] = input.value;
                    updateCustomInfo();
                });
                if (input.dataset.shareFor === focusedId) {
                    input.focus();
                }
            });
            updateCustomInfo();
        }
    }

    function updateCustomInfo() {
        const amountCents = toCents(currentAmount() ?? 0);
        const values = members.map(m => parseMoney(customAmounts[m.userId]));
        if (values.some(Number.isNaN)) {
            shareInfo.className = 'small mt-2 text-danger';
            shareInfo.textContent = 'Paylara yalnızca sayı yaz (en fazla 2 ondalık, örn. 120,50).';
            return;
        }
        const remaining = amountCents - values.reduce((sum, v) => sum + toCents(v), 0);
        if (remaining === 0) {
            shareInfo.className = 'small mt-2 text-success';
            shareInfo.innerHTML = '<i class="bi bi-check-circle me-1"></i>Paylar tutarla eşit.';
        } else {
            shareInfo.className = 'small mt-2 text-danger';
            shareInfo.textContent = remaining > 0
                ? `Dağıtılacak ${formatMoney(remaining / 100)} kaldı.`
                : `Paylar tutarı ${formatMoney(-remaining / 100)} aşıyor.`;
        }
    }

    // --- Form (ekleme ve düzenleme) ---
    const modalEl = document.getElementById('expenseModal');
    const modal = modalEl ? new bootstrap.Modal(modalEl) : null;
    const form = document.getElementById('expenseForm');
    const formError = document.getElementById('formError');
    let editingId = null;

    function setSplitMode(mode) {
        // Kişi kişiye geçerken kutular boşsa eşit bölüşümle doldur, kullanıcı oradan düzeltsin
        if (mode === 'custom' && Object.values(customAmounts).every(v => !v)) {
            const ids = members.map(m => m.userId).filter(id => participantIds.has(id));
            if (ids.length) {
                const split = splitEqually(toCents(currentAmount() ?? 0), ids);
                customAmounts = Object.fromEntries(
                    ids.map(id => [id, split[id] ? (split[id] / 100).toFixed(2).replace('.', ',') : '']));
            }
        }
        splitMode = mode;
        document.getElementById(mode === 'equal' ? 'splitEqual' : 'splitCustom').checked = true;
        renderShares();
    }

    function openForm(expense) {
        editingId = expense?.id ?? null;
        formError.classList.add('d-none');
        document.getElementById('expenseModalTitle').textContent = expense ? 'Harcamayı Düzenle' : 'Harcama Ekle';

        document.getElementById('expDescription').value = expense?.description ?? '';
        document.getElementById('expDate').value = expense?.date ?? defaultDate;
        const paidBy = expense?.paidById ?? currentUserId;
        // Gezinin üyesi olmayan Admin harcama girerse varsayılan ödeyen ilk üye olur
        document.getElementById('expPaidBy').value = members.some(m => m.userId === paidBy) ? paidBy : (members[0]?.userId ?? '');
        calc.expression = expense ? String(expense.amount).replace('.', ',') : '';

        if (expense) {
            participantIds = new Set(expense.shares.map(s => s.userId));
            customAmounts = Object.fromEntries(expense.shares.map(s => [s.userId, String(s.shareAmount).replace('.', ',')]));
        } else {
            participantIds = new Set(members.map(m => m.userId));   // varsayılan: herkes
            customAmounts = {};
        }
        splitMode = expense?.splitMode ?? 'equal';
        document.getElementById(splitMode === 'equal' ? 'splitEqual' : 'splitCustom').checked = true;

        renderCalc();
        modal.show();
    }

    async function submitForm(event) {
        event.preventDefault();
        formError.classList.add('d-none');

        // Kullanıcı "=" tuşuna basmadan kaydederse ifade yine hesaplanır
        const amount = currentAmount();
        const problems = [];
        const description = document.getElementById('expDescription').value.trim();
        if (description.length < 2) {
            problems.push('Açıklama en az 2 karakter olmalı.');
        }
        if (amount === null || amount <= 0) {
            problems.push('Tuş takımından 0\'dan büyük bir tutar gir.');
        }

        const body = {
            description,
            amount,
            date: document.getElementById('expDate').value || null,
            paidById: document.getElementById('expPaidBy').value,
            splitMode
        };

        if (splitMode === 'equal') {
            body.participantIds = members.map(m => m.userId).filter(id => participantIds.has(id));
            if (body.participantIds.length === 0) {
                problems.push('Harcamayı paylaşacak en az bir kişi seç.');
            }
        } else {
            body.shares = members
                .map(m => ({ userId: m.userId, amount: parseMoney(customAmounts[m.userId]) }))
                .filter(s => s.amount !== 0);
            const sumCents = body.shares.reduce((sum, s) => sum + toCents(s.amount), 0);
            if (body.shares.some(s => Number.isNaN(s.amount))) {
                problems.push('Paylara yalnızca sayı yaz.');
            } else if (amount !== null && sumCents !== toCents(amount)) {
                problems.push('Payların toplamı tutara eşit olmalı.');
            }
        }

        if (problems.length) {
            formError.textContent = problems.join(' ');
            formError.classList.remove('d-none');
            return;
        }

        const saveButton = document.getElementById('saveExpenseBtn');
        saveButton.disabled = true;
        try {
            await api(editingId ? `/api/expenses/${editingId}` : `/api/trips/${tripId}/expenses`, {
                method: editingId ? 'PUT' : 'POST',
                body: JSON.stringify(body)
            });
            modal.hide();
            await load();
        } catch (error) {
            formError.textContent = error.message;
            formError.classList.remove('d-none');
        } finally {
            saveButton.disabled = false;
        }
    }

    if (canEdit) {
        document.getElementById('addExpenseBtn').addEventListener('click', () => openForm(null));
        form.addEventListener('submit', submitForm);
        document.querySelectorAll('input[name="splitMode"]').forEach(radio => {
            radio.addEventListener('change', () => setSplitMode(radio.value));
        });
        // Pencere açılınca tuş takımı klavyeden de kullanılabilsin
        modalEl.addEventListener('shown.bs.modal', () => {
            if (editingId === null) {
                calc.displayEl.focus();
            }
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

    function startLiveUpdates() {
        if (typeof signalR === 'undefined') {
            setLiveStatus('disconnected');
            return;
        }

        const connection = new signalR.HubConnectionBuilder()
            .withUrl('/hubs/trip')
            .withAutomaticReconnect()
            .build();

        connection.on('ExpenseChanged', event => {
            if (event.userId !== currentUserId) {
                showToast(`${event.userName} ${event.message}.`);
                load();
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
