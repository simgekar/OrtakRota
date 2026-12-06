// Günlük Plan: günlere sürükle-bırak etkinlik kartları (SortableJS),
// günün rotası haritada (Leaflet) ve anlık güncelleme (SignalR)
(function () {
    const app = document.getElementById('planApp');
    if (!app || typeof Sortable === 'undefined' || typeof L === 'undefined') {
        return;
    }

    const tripId = app.dataset.tripId;
    const dayCount = Number(app.dataset.dayCount);
    const canEdit = app.dataset.canEdit === 'true';
    const currentUserId = app.dataset.userId;

    const categoryIcons = {
        Sight: 'bi-camera',
        Food: 'bi-cup-hot',
        Museum: 'bi-bank',
        Accommodation: 'bi-house',
        Shopping: 'bi-bag',
        Other: 'bi-geo-alt'
    };

    const pageErrorEl = document.getElementById('pageError');
    const poolList = document.getElementById('poolList');
    const poolEmpty = document.getElementById('poolEmpty');
    const mapTitle = document.getElementById('mapTitle');
    const dayLists = Array.from(document.querySelectorAll('.day-list'));

    let items = [];        // plandaki kartlar (API: /api/trips/{id}/itinerary)
    let places = [];       // fikir havuzu (API: /api/trips/{id}/places)
    let selectedDay = 1;   // haritada rotası gösterilen gün
    let saving = false;    // sürükleme kaydedilirken gelen yenilemeleri ertele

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
            }
            throw new Error(message);
        }
        return response.status === 204 ? null : response.json();
    }

    // --- Harita: seçili günün durakları numaralı işaretler ve çizgiyle ---
    const map = L.map('planMap').setView([39.0, 35.0], 6);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> katkıcıları'
    }).addTo(map);
    const routeLayer = L.layerGroup().addTo(map);

    function drawRoute() {
        routeLayer.clearLayers();
        const stops = items
            .filter(i => i.dayNumber === selectedDay)
            .sort((a, b) => a.orderIndex - b.orderIndex);

        mapTitle.textContent = `${selectedDay}. günün rotası` + (stops.length ? ` (${stops.length} durak)` : ' (henüz durak yok)');
        document.querySelectorAll('.day-card').forEach(card => {
            card.classList.toggle('selected', Number(card.dataset.day) === selectedDay);
        });

        if (stops.length === 0) {
            return;
        }

        const points = stops.map(s => [s.latitude, s.longitude]);
        stops.forEach((stop, index) => {
            const icon = L.divIcon({ className: 'route-number', html: String(index + 1), iconSize: [26, 26] });
            L.marker([stop.latitude, stop.longitude], { icon })
                .bindPopup(`<strong>${index + 1}. ${escapeHtml(stop.placeName)}</strong>` + (stop.startTime ? `<br>${stop.startTime}` : ''))
                .addTo(routeLayer);
        });
        if (points.length > 1) {
            L.polyline(points, { color: '#1f6f8b', weight: 4, opacity: 0.8, dashArray: '6 8' }).addTo(routeLayer);
        }
        map.fitBounds(L.latLngBounds(points), { padding: [40, 40], maxZoom: 15 });
    }

    function selectDay(day) {
        selectedDay = day;
        drawRoute();
    }

    document.querySelectorAll('.day-header').forEach(header => {
        header.addEventListener('click', () => selectDay(Number(header.closest('.day-card').dataset.day)));
    });
    document.querySelectorAll('#dayNav [data-day]').forEach(link => {
        link.addEventListener('click', () => selectDay(Number(link.dataset.day)));
    });

    // --- Kartlar ---
    function createPlanCard(item, position) {
        const card = document.createElement('div');
        card.className = 'card plan-card';
        card.dataset.id = item.id;
        const icon = categoryIcons[item.category] || 'bi-geo-alt';
        const disabled = canEdit ? '' : 'disabled';

        card.innerHTML = `
            <div class="card-body p-2 d-flex align-items-start gap-2">
                ${canEdit ? '<i class="bi bi-grip-vertical drag-handle fs-5 mt-1"></i>' : ''}
                <span class="order-badge">${position}</span>
                <div class="flex-grow-1">
                    <div class="d-flex justify-content-between align-items-start gap-2">
                        <div class="fw-bold"><i class="bi ${icon} me-1"></i>${escapeHtml(item.placeName)}</div>
                        ${canEdit ? '<button type="button" class="btn btn-sm btn-outline-danger py-0 px-1" data-action="remove" title="Plandan çıkar"><i class="bi bi-x-lg"></i></button>' : ''}
                    </div>
                    <div class="small text-muted mb-1">${escapeHtml(item.categoryName)}</div>
                    <div class="d-flex flex-wrap gap-2">
                        <input type="time" class="form-control form-control-sm" style="max-width: 120px;"
                               value="${item.startTime || ''}" data-field="time" ${disabled} aria-label="Saat" />
                        <input type="text" class="form-control form-control-sm flex-grow-1" style="min-width: 140px;"
                               value="${escapeHtml(item.note || '')}" maxlength="250" placeholder="Not (örn. bilet al)"
                               data-field="note" ${disabled} aria-label="Not" />
                    </div>
                </div>
            </div>`;

        if (canEdit) {
            card.querySelector('[data-action="remove"]').addEventListener('click', () => removeItem(item));
            const timeInput = card.querySelector('[data-field="time"]');
            const noteInput = card.querySelector('[data-field="note"]');
            const save = () => updateItem(item, timeInput.value, noteInput.value);
            timeInput.addEventListener('change', save);
            noteInput.addEventListener('change', save);
        }
        return card;
    }

    function createPoolCard(place) {
        const card = document.createElement('div');
        card.className = 'card pool-card';
        card.dataset.placeId = place.id;
        const icon = categoryIcons[place.category] || 'bi-geo-alt';
        card.innerHTML = `
            <div class="card-body p-2 d-flex align-items-center gap-2">
                ${canEdit ? '<i class="bi bi-grip-vertical drag-handle"></i>' : ''}
                <div class="flex-grow-1 small">
                    <div class="fw-bold"><i class="bi ${icon} me-1"></i>${escapeHtml(place.name)}</div>
                    <div class="text-muted">${escapeHtml(place.categoryName)}</div>
                </div>
                <span class="badge bg-light text-dark border" title="Puan"><i class="bi bi-heart-fill text-danger me-1"></i>${place.score}</span>
            </div>`;
        return card;
    }

    function render() {
        for (const list of dayLists) {
            const day = Number(list.dataset.day);
            const dayItems = items
                .filter(i => i.dayNumber === day)
                .sort((a, b) => a.orderIndex - b.orderIndex);

            list.innerHTML = '';
            dayItems.forEach((item, index) => list.appendChild(createPlanCard(item, index + 1)));
            list.classList.toggle('is-empty', dayItems.length === 0);
            list.closest('.day-card').querySelector('.day-count').textContent = `${dayItems.length} durak`;
        }

        poolList.innerHTML = '';
        places.forEach(place => poolList.appendChild(createPoolCard(place)));
        poolEmpty.classList.toggle('d-none', places.length > 0);

        drawRoute();
    }

    async function load() {
        pageErrorEl.classList.add('d-none');
        try {
            const [itemsResult, placesResult] = await Promise.all([
                api(`/api/trips/${tripId}/itinerary`),
                api(`/api/trips/${tripId}/places`)
            ]);
            items = itemsResult;
            places = placesResult;
            render();
        } catch (error) {
            showPageError('Plan yüklenemedi: ' + error.message);
        }
    }

    // --- Sürükle-bırak ---
    // Bir günün listesindeki kartların sırasını DOM'dan okur
    function readDayOrder(list) {
        return {
            dayNumber: Number(list.dataset.day),
            itemIds: Array.from(list.querySelectorAll('.plan-card')).map(card => Number(card.dataset.id))
        };
    }

    async function saveOrder(lists) {
        const days = Array.from(new Set(lists)).map(readDayOrder);
        await api(`/api/trips/${tripId}/itinerary/order`, {
            method: 'PUT',
            body: JSON.stringify({ days })
        });
    }

    async function afterDrag(task) {
        saving = true;
        try {
            await task();
        } catch (error) {
            showPageError(error.message);
        } finally {
            saving = false;
            await load();
        }
    }

    if (canEdit) {
        // Fikir havuzu: kartlar kopyalanarak günlere taşınır, havuzun kendisi değişmez
        Sortable.create(poolList, {
            group: { name: 'plan', pull: 'clone', put: false },
            sort: false,
            animation: 150
        });

        for (const list of dayLists) {
            Sortable.create(list, {
                group: { name: 'plan', pull: true, put: true },
                animation: 150,
                handle: '.drag-handle',
                filter: 'input, button',
                preventOnFilter: false,

                // Aynı gün içinde sıra değişti
                onUpdate: () => afterDrag(() => saveOrder([list])),

                // Bu güne bir kart geldi: havuzdan yeni mekan ya da başka günden taşınan kart
                onAdd: event => afterDrag(async () => {
                    const dropped = event.item;
                    selectedDay = Number(list.dataset.day);

                    if (dropped.dataset.placeId) {
                        const created = await api(`/api/trips/${tripId}/itinerary`, {
                            method: 'POST',
                            body: JSON.stringify({
                                placeId: Number(dropped.dataset.placeId),
                                dayNumber: Number(list.dataset.day)
                            })
                        });
                        // Havuzdan gelen kopyayı yeni oluşan kartın kimliğiyle işaretle, sonra sırayı kaydet
                        dropped.classList.remove('pool-card');
                        dropped.classList.add('plan-card');
                        dropped.dataset.id = created.id;
                        delete dropped.dataset.placeId;
                        await saveOrder([list]);
                    } else {
                        await saveOrder([event.from, list]);
                    }
                })
            });
        }
    }

    async function updateItem(item, time, note) {
        try {
            await api(`/api/itinerary/${item.id}`, {
                method: 'PUT',
                body: JSON.stringify({ startTime: time || null, note: note.trim() || null })
            });
            item.startTime = time || null;
            item.note = note.trim() || null;
            drawRoute();
        } catch (error) {
            showPageError(error.message);
            await load();
        }
    }

    async function removeItem(item) {
        if (!confirm(`"${item.placeName}" ${item.dayNumber}. günden çıkarılsın mı? (Mekan fikir havuzunda kalır.)`)) {
            return;
        }
        await afterDrag(async () => {
            await api(`/api/itinerary/${item.id}`, { method: 'DELETE' });
            // Kalan kartların sırasını boşluksuz kaydet
            const list = dayLists.find(l => Number(l.dataset.day) === item.dayNumber);
            list.querySelector(`.plan-card[data-id="${item.id}"]`)?.remove();
            await saveOrder([list]);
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

    function reloadIfIdle() {
        if (!saving) {
            load();
        }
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

        connection.on('ItineraryChanged', event => {
            if (event.userId !== currentUserId) {
                showToast(`${event.userName} ${event.message}.`);
                reloadIfIdle();
            }
        });

        // Fikir havuzundaki değişiklikler (yeni mekan, oy) havuz listesini etkiler
        connection.on('PlaceChanged', reloadIfIdle);
        connection.on('VoteChanged', reloadIfIdle);

        async function joinTrip() {
            const joined = await connection.invoke('JoinTrip', Number(tripId));
            setLiveStatus(joined ? 'connected' : 'disconnected');
        }

        connection.onreconnecting(() => setLiveStatus('reconnecting'));
        connection.onreconnected(async () => {
            await joinTrip();
            reloadIfIdle();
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

    if (dayCount < 1) {
        showPageError('Gezinin tarihleri geçersiz.');
        return;
    }

    load();
    startLiveUpdates();
})();
