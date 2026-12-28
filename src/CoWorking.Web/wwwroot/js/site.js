// CoWorking — tương tác phía trình duyệt: menu, phím tắt, lưới dữ liệu, biểu đồ, dashboard.
(function () {
    'use strict';
    const html = document.documentElement;
    const lang = (window.CW && CW.lang) || 'vi';
    const userKey = (window.CW && CW.user) || '0';
    const t = (vi, en) => (lang === 'en' ? en : vi);
    const store = {
        get(k, d) { try { const v = localStorage.getItem(k); return v === null ? d : JSON.parse(v); } catch { return d; } },
        set(k, v) { try { localStorage.setItem(k, JSON.stringify(v)); } catch { /* bộ nhớ đầy hoặc bị chặn */ } },
        del(k) { try { localStorage.removeItem(k); } catch { } }
    };
    const token = () => document.querySelector('input[name="__RequestVerificationToken"]')?.value;

    // ───────────── Menu ─────────────
    const isMobile = () => matchMedia('(max-width: 991.98px)').matches;
    function toggleMenu() {
        if (isMobile() && (html.dataset.menu === 'left' || html.dataset.menu === 'right')) {
            html.classList.toggle('menu-open');
            return;
        }
        const collapsed = html.dataset.collapsed === '1';
        if (collapsed) delete html.dataset.collapsed; else html.dataset.collapsed = '1';
        localStorage.setItem('cw.menu.collapsed', collapsed ? '0' : '1');
    }
    const groupState = store.get('cw.menu.groups', {});
    function setGroup(g, open) {
        g.classList.toggle('collapsed', !open);
        g.querySelector('.menu-group-toggle')?.setAttribute('aria-expanded', String(open));
        groupState[g.dataset.group] = open;
    }
    function setAllGroups(open) {
        document.querySelectorAll('.app-sidebar .menu-group').forEach(g => setGroup(g, open));
        store.set('cw.menu.groups', groupState);
        if (!open) document.querySelectorAll('.hmenu .dropdown-menu.show').forEach(m => bootstrap.Dropdown.getInstance(m.previousElementSibling)?.hide());
    }
    document.querySelectorAll('.app-sidebar .menu-group').forEach(g => {
        const saved = groupState[g.dataset.group];
        setGroup(g, saved === undefined ? true : saved || g.classList.contains('has-active'));
    });

    const menuFilter = document.getElementById('menuFilter');
    menuFilter?.addEventListener('input', () => {
        const q = menuFilter.value.trim().toLowerCase();
        document.querySelectorAll('.app-sidebar .menu-group').forEach(g => {
            let any = false;
            g.querySelectorAll('.menu-link').forEach(a => {
                const hit = !q || a.textContent.toLowerCase().includes(q);
                a.closest('li').classList.toggle('filtered-out', !hit);
                any ||= hit;
            });
            g.classList.toggle('filtered-out', !any);
            if (q) g.classList.remove('collapsed');
        });
    });
    menuFilter?.addEventListener('keydown', e => {
        if (e.key === 'Enter') { document.querySelector('.app-sidebar li:not(.filtered-out) .menu-link')?.click(); }
        if (e.key === 'Escape') { menuFilter.value = ''; menuFilter.dispatchEvent(new Event('input')); menuFilter.blur(); }
    });

    function toggleTheme() {
        const dark = html.dataset.bsTheme !== 'dark';
        html.dataset.bsTheme = dark ? 'dark' : 'light';
        document.querySelectorAll('.cw-chart').forEach(drawChart);
    }

    document.addEventListener('click', e => {
        const el = e.target.closest('[data-action]');
        if (!el) return;
        const a = el.dataset.action;
        if (a === 'toggle-menu') { e.preventDefault(); toggleMenu(); }
        else if (a === 'toggle-group') { const g = el.closest('.menu-group'); setGroup(g, g.classList.contains('collapsed')); store.set('cw.menu.groups', groupState); }
        else if (a === 'expand-all') setAllGroups(true);
        else if (a === 'collapse-all') setAllGroups(false);
        else if (a === 'toggle-theme') toggleTheme();
        else if (a === 'shortcuts') showShortcuts();
    });
    document.addEventListener('click', e => {
        if (html.classList.contains('menu-open') && !e.target.closest('.app-sidebar,[data-action=toggle-menu]')) html.classList.remove('menu-open');
    });

    // ───────────── Phím tắt ─────────────
    function showShortcuts() {
        const m = document.getElementById('shortcutModal');
        if (m) bootstrap.Modal.getOrCreateInstance(m).show();
    }
    const typing = el => el && (el.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(el.tagName));
    let pendingG = 0;
    document.addEventListener('keydown', e => {
        if (e.altKey && !e.ctrlKey && !e.metaKey) {
            const k = e.key.toLowerCase();
            if (k === 'm') { e.preventDefault(); toggleMenu(); return; }
            if (e.code === 'BracketRight') { e.preventDefault(); setAllGroups(true); return; }
            if (e.code === 'BracketLeft') { e.preventDefault(); setAllGroups(false); return; }
            if (k === 't') { e.preventDefault(); toggleTheme(); return; }
            if (k === 'n') { const add = document.querySelector('[data-hotkey=new]'); if (add) { e.preventDefault(); add.click(); } return; }
        }
        if (typing(e.target) || e.ctrlKey || e.metaKey || e.altKey) return;
        if (e.key === '?') { e.preventDefault(); showShortcuts(); return; }
        if (e.key === '/') {
            const box = document.querySelector('[data-page-search]') || menuFilter;
            if (box) { e.preventDefault(); if (html.dataset.collapsed === '1' && box === menuFilter) toggleMenu(); box.focus(); box.select?.(); }
            return;
        }
        if (pendingG && Date.now() - pendingG < 1000) {
            pendingG = 0;
            const link = document.querySelector(`a[data-shortcut="${CSS.escape(e.key.toLowerCase())}"]`);
            if (link) { e.preventDefault(); link.click(); }
            return;
        }
        if (e.key === 'g') pendingG = Date.now();
    });

    // ───────────── Tiện ích chung ─────────────
    // Giữ lựa chọn của các ô lọc (select) theo tham số trên URL.
    const params = new URLSearchParams(location.search);
    document.querySelectorAll('form[method=get] select[name]').forEach(s => {
        if (params.has(s.name) && s.name !== 'size') s.value = params.get(s.name);
    });
    document.querySelectorAll('[data-autohide]').forEach(a => setTimeout(() => bootstrap.Alert.getOrCreateInstance(a)?.close(), 6000));
    document.addEventListener('submit', e => {
        const msg = e.target.dataset.confirm || e.submitter?.dataset.confirm;
        if (msg && !confirm(msg)) e.preventDefault();
    });
    document.querySelectorAll('[data-bs-toggle="tooltip"]').forEach(el => new bootstrap.Tooltip(el));

    // ───────────── Lưới dữ liệu: ẩn/hiện, kéo thả, đổi độ rộng cột ─────────────
    function initGrid(table) {
        const head = table.tHead?.rows[0];
        if (!head) return;
        const keys = [...head.cells].map((th, i) => th.dataset.col || ('c' + i));
        const labels = [...head.cells].map((th, i) => th.textContent.trim() || t('Thao tác', 'Actions'));
        const storeKey = `cw.grid.${table.dataset.grid}.${userKey}`;
        const n = keys.length;
        // Gắn khóa cột cho từng ô (bỏ qua dòng có colspan).
        const rows = () => [...table.rows].filter(r => r.cells.length === n);
        rows().forEach(r => [...r.cells].forEach((c, i) => { c.dataset.colKey = keys[i]; }));
        // Ưu tiên cấu hình lưu trên máy chủ (theo người dùng, dùng được ở mọi máy); trình duyệt chỉ là bản sao dự phòng.
        const gridKey = table.dataset.grid;
        let fromServer = null;
        try { const raw = window.CW?.grids?.[gridKey]; fromServer = raw ? JSON.parse(raw) : null; } catch { fromServer = null; }
        let state = fromServer || store.get(storeKey, null);
        const valid = s => s && Array.isArray(s.order) && s.order.length === n && keys.every(k => s.order.includes(k));
        const migrateLocal = !fromServer && valid(state);
        if (!valid(state)) state = { order: [...keys], hidden: [], widths: {} };
        // Gom các thay đổi liên tiếp (kéo độ rộng...) rồi gửi một lần; nếu rời trang khi còn chờ thì gửi ngay bằng keepalive
        // để máy chủ không giữ bản cũ (bản cũ sẽ đè lên thay đổi mới ở lần mở trang sau).
        let pushTimer, pending;
        const send = () => {
            clearTimeout(pushTimer);
            if (pending === undefined) return;
            const body = JSON.stringify({ key: gridKey, json: pending });
            pending = undefined;
            fetch('/Settings/Grid', {
                method: 'POST', keepalive: true, headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token() }, body
            }).catch(() => { /* mất mạng: vẫn còn bản trên trình duyệt */ });
        };
        const push = (json, now) => { pending = json; clearTimeout(pushTimer); if (now) send(); else pushTimer = setTimeout(send, 600); };
        window.addEventListener('pagehide', send);
        document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'hidden') send(); });

        function apply() {
            rows().forEach(r => {
                const byKey = {};
                [...r.cells].forEach(c => { byKey[c.dataset.colKey] = c; });
                state.order.forEach(k => r.appendChild(byKey[k]));
                [...r.cells].forEach(c => {
                    const k = c.dataset.colKey;
                    c.hidden = state.hidden.includes(k);
                    const w = state.widths[k];
                    c.style.width = c.style.minWidth = c.style.maxWidth = w ? w + 'px' : '';
                    c.classList.toggle('cw-sized', !!w);
                });
            });
            menu.querySelectorAll('input[type=checkbox]').forEach(cb => { cb.checked = !state.hidden.includes(cb.value); });
        }
        const save = () => { store.set(storeKey, state); push(JSON.stringify(state)); };

        // Thanh công cụ: chọn cột + khôi phục.
        const bar = document.createElement('div');
        bar.className = 'grid-toolbar d-print-none';
        bar.innerHTML = `<div class="dropdown">
            <button class="btn btn-sm btn-outline-secondary dropdown-toggle" data-bs-toggle="dropdown" data-bs-auto-close="outside" type="button">
              <i class="bi bi-layout-three-columns"></i> ${t('Cột', 'Columns')}</button>
            <div class="dropdown-menu dropdown-menu-end p-2"></div></div>
            <button class="btn btn-sm btn-outline-secondary" type="button" data-reset title="${t('Khôi phục thứ tự, độ rộng, cột ẩn', 'Reset order, widths, hidden columns')}"><i class="bi bi-arrow-counterclockwise"></i></button>`;
        const menu = bar.querySelector('.dropdown-menu');
        menu.innerHTML = `<div class="small text-body-secondary mb-1">${t('Kéo tiêu đề cột để đổi thứ tự, kéo mép phải để đổi độ rộng.', 'Drag a column header to reorder, drag its right edge to resize.')}</div>` +
            keys.map((k, i) => `<label class="dropdown-item d-flex gap-2 rounded"><input type="checkbox" class="form-check-input" value="${k}"> <span>${escapeHtml(labels[i])}</span></label>`).join('');
        menu.addEventListener('change', e => {
            const k = e.target.value;
            state.hidden = e.target.checked ? state.hidden.filter(x => x !== k) : [...state.hidden, k];
            if (state.hidden.length >= n) state.hidden = state.hidden.filter(x => x !== k);
            save(); apply();
        });
        bar.querySelector('[data-reset]').addEventListener('click', () => {
            state = { order: [...keys], hidden: [], widths: {} };
            store.del(storeKey); push(null, true); apply();
        });
        const host = table.closest('.grid-card') || table.closest('.table-responsive') || table;
        host.parentNode.insertBefore(bar, host);

        // Kéo thả tiêu đề cột.
        let dragKey = null;
        [...head.cells].forEach(th => {
            th.draggable = true;
            th.addEventListener('dragstart', e => { dragKey = th.dataset.colKey; e.dataTransfer.effectAllowed = 'move'; e.dataTransfer.setData('text/plain', dragKey); });
            th.addEventListener('dragover', e => { if (dragKey) { e.preventDefault(); th.classList.add('drag-over'); } });
            th.addEventListener('dragleave', () => th.classList.remove('drag-over'));
            th.addEventListener('drop', e => {
                e.preventDefault(); th.classList.remove('drag-over');
                const target = th.dataset.colKey;
                if (!dragKey || dragKey === target) return;
                state.order = state.order.filter(k => k !== dragKey);
                state.order.splice(state.order.indexOf(target), 0, dragKey);
                dragKey = null; save(); apply();
            });
            th.addEventListener('dragend', () => { dragKey = null; });

            // Đổi độ rộng.
            const grip = document.createElement('span');
            grip.className = 'col-resizer';
            grip.title = t('Kéo để đổi độ rộng, nhấp đúp để tự động', 'Drag to resize, double-click for auto');
            th.appendChild(grip);
            grip.addEventListener('mousedown', e => {
                e.preventDefault(); e.stopPropagation();
                th.draggable = false; grip.classList.add('active');
                const startX = e.clientX, startW = th.getBoundingClientRect().width;
                const rtl = getComputedStyle(table).direction === 'rtl';
                const move = ev => {
                    const w = Math.max(48, Math.round(startW + (ev.clientX - startX) * (rtl ? -1 : 1)));
                    state.widths[th.dataset.colKey] = w; apply();
                };
                const up = () => {
                    document.removeEventListener('mousemove', move); document.removeEventListener('mouseup', up);
                    th.draggable = true; grip.classList.remove('active'); save();
                };
                document.addEventListener('mousemove', move); document.addEventListener('mouseup', up);
            });
            grip.addEventListener('dblclick', e => { e.stopPropagation(); delete state.widths[th.dataset.colKey]; save(); apply(); });
            grip.addEventListener('click', e => e.stopPropagation());
        });
        apply();
        if (migrateLocal) save(); // chuyển cấu hình cũ trên trình duyệt lên máy chủ
    }
    function escapeHtml(s) { return String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c])); }
    document.querySelectorAll('table[data-grid]').forEach(initGrid);

    // ───────────── Biểu đồ SVG (cột, đường, thanh ngang) ─────────────
    const NS = 'http://www.w3.org/2000/svg';
    const nf = new Intl.NumberFormat(lang === 'en' ? 'en-US' : 'vi-VN', { maximumFractionDigits: 1 });
    const cf = new Intl.NumberFormat(lang === 'en' ? 'en-US' : 'vi-VN', { notation: 'compact', maximumFractionDigits: 1 });
    const seriesColor = i => getComputedStyle(html).getPropertyValue(`--series-${(i % 8) + 1}`).trim();
    function fmt(v, d, compact) {
        if (v === null || v === undefined) return '–';
        const s = compact && Math.abs(v) >= 10000 ? cf.format(v) : nf.format(v);
        return d.pct ? s + '%' : d.money ? s + ' ₫' : s;
    }
    function niceMax(v) {
        if (v <= 0) return 1;
        const p = Math.pow(10, Math.floor(Math.log10(v)));
        const m = v / p;
        return (m <= 1 ? 1 : m <= 2 ? 2 : m <= 2.5 ? 2.5 : m <= 5 ? 5 : 10) * p;
    }
    const el = (tag, attrs, parent) => {
        const n = document.createElementNS(NS, tag);
        for (const k in attrs) n.setAttribute(k, attrs[k]);
        parent?.appendChild(n);
        return n;
    };
    function roundedBar(x, y, w, h, r, horizontal) {
        r = Math.min(r, horizontal ? h / 2 : w / 2, horizontal ? w : h);
        if (h <= 0 || w <= 0) return '';
        if (horizontal) // đầu bo tròn ở bên phải, gốc vuông
            return `M${x},${y}H${x + w - r}Q${x + w},${y} ${x + w},${y + r}V${y + h - r}Q${x + w},${y + h} ${x + w - r},${y + h}H${x}Z`;
        return `M${x},${y + h}V${y + r}Q${x},${y} ${x + r},${y}H${x + w - r}Q${x + w},${y} ${x + w},${y + r}V${y + h}Z`;
    }

    function drawChart(box) {
        let d;
        try { d = JSON.parse(box.dataset.chart); } catch { return; }
        if (!d || !d.labels || !d.series?.length) return;
        box.innerHTML = '';
        const multi = d.series.length > 1;
        if (multi) {
            const lg = document.createElement('div');
            lg.className = 'cw-legend';
            lg.innerHTML = d.series.map((s, i) => `<span><span class="sw" style="background:${seriesColor(i)}"></span>${escapeHtml(s.name)}</span>`).join('');
            box.appendChild(lg);
        }
        const W = Math.max(box.clientWidth, 240);
        const horizontal = d.type === 'hbar';
        const H = horizontal ? Math.max(120, d.labels.length * 30 + 30) : (+box.dataset.height || 260);
        const svg = el('svg', { viewBox: `0 0 ${W} ${H}`, height: H }, null);
        box.appendChild(svg);
        const tip = document.createElement('div');
        tip.className = 'cw-tooltip'; tip.hidden = true;
        box.appendChild(tip);
        const all = d.series.flatMap(s => s.values).filter(v => v !== null);
        const max = niceMax(Math.max(0, ...all));
        const min = Math.min(0, ...all);
        const showTip = (evt, html) => {
            tip.innerHTML = html; tip.hidden = false;
            const r = box.getBoundingClientRect();
            let x = evt.clientX - r.left + 12, y = evt.clientY - r.top + 12;
            if (x + tip.offsetWidth > r.width) x = evt.clientX - r.left - tip.offsetWidth - 12;
            tip.style.left = x + 'px'; tip.style.top = y + 'px';
        };
        const hideTip = () => { tip.hidden = true; };
        const tipHtml = i => `<div class="fw-semibold mb-1">${escapeHtml(d.labels[i])}</div>` +
            d.series.map((s, k) => `<div><span class="sw" style="background:${seriesColor(k)}"></span>${multi ? escapeHtml(s.name) + ': ' : ''}<b>${fmt(s.values[i], d)}</b></div>`).join('');

        if (horizontal) {
            const labelW = Math.min(180, Math.max(60, ...d.labels.map(l => String(l).length * 6.5)));
            const left = labelW + 8, right = 70, top = 4;
            const plotW = W - left - right;
            const band = (H - top - 20) / d.labels.length;
            const barH = Math.min(24, band * 0.7 / d.series.length);
            const xs = v => left + (Math.max(v, 0) / max) * plotW;
            const g = el('g', { class: 'grid' }, svg);
            for (let k = 0; k <= 4; k++) {
                const x = left + plotW * k / 4;
                el('line', { x1: x, x2: x, y1: top, y2: H - 18 }, g);
                el('text', { x, y: H - 4, 'text-anchor': 'middle' }, svg).textContent = fmt(max * k / 4, d, true);
            }
            d.labels.forEach((lab, i) => {
                const y0 = top + i * band;
                const grp = el('g', { class: 'band' }, svg);
                const txt = el('text', { x: labelW, y: y0 + band / 2 + 4, 'text-anchor': 'end' }, grp);
                txt.textContent = String(lab).length > 28 ? String(lab).slice(0, 27) + '…' : lab;
                d.series.forEach((s, k) => {
                    const v = s.values[i] ?? 0;
                    const y = y0 + (band - barH * d.series.length - 2 * (d.series.length - 1)) / 2 + k * (barH + 2);
                    el('path', { d: roundedBar(left, y, xs(v) - left, barH, 4, true), fill: seriesColor(k), class: 'mark' }, grp);
                    if (!multi) el('text', { x: xs(v) + 6, y: y + barH / 2 + 4, class: 'value-label' }, grp).textContent = fmt(v, d, true);
                });
                const hit = el('rect', { x: 0, y: y0, width: W, height: band, class: 'hit' }, grp);
                hit.addEventListener('mousemove', e => showTip(e, tipHtml(i)));
                hit.addEventListener('mouseleave', hideTip);
            });
            el('line', { x1: left, x2: left, y1: top, y2: H - 18, class: 'baseline' }, svg);
            return;
        }

        const left = 56, right = 12, top = 10, bottom = 28;
        const plotW = W - left - right, plotH = H - top - bottom;
        const ys = v => top + plotH - ((v - min) / (max - min)) * plotH;
        const g = el('g', { class: 'grid' }, svg);
        for (let k = 0; k <= 4; k++) {
            const v = min + (max - min) * k / 4, y = ys(v);
            el('line', { x1: left, x2: W - right, y1: y, y2: y }, g);
            el('text', { x: left - 6, y: y + 4, 'text-anchor': 'end' }, svg).textContent = fmt(v, d, true);
        }
        const n = d.labels.length;
        const band = plotW / n;
        const every = Math.ceil(n / Math.max(1, Math.floor(plotW / 64)));
        d.labels.forEach((lab, i) => {
            if (i % every === 0) el('text', { x: left + band * i + band / 2, y: H - 8, 'text-anchor': 'middle' }, svg).textContent = String(lab).length > 12 ? String(lab).slice(0, 11) + '…' : lab;
        });
        el('line', { x1: left, x2: W - right, y1: ys(0), y2: ys(0), class: 'baseline' }, svg);

        if (d.type === 'line') {
            const cross = el('line', { y1: top, y2: top + plotH, class: 'crosshair', visibility: 'hidden' }, svg);
            d.series.forEach((s, k) => {
                const pts = s.values.map((v, i) => v === null ? null : [left + band * i + band / 2, ys(v)]);
                const path = pts.reduce((acc, p, i) => p ? acc + (acc && pts[i - 1] ? 'L' : 'M') + p[0] + ',' + p[1] : acc, '');
                el('path', { d: path, fill: 'none', stroke: seriesColor(k), 'stroke-width': 2, 'stroke-linejoin': 'round', 'stroke-linecap': 'round' }, svg);
                const last = [...pts].reverse().find(p => p);
                if (last) {
                    el('circle', { cx: last[0], cy: last[1], r: 4, fill: seriesColor(k), stroke: 'var(--chart-surface)', 'stroke-width': 2 }, svg);
                    if (!multi) el('text', { x: last[0], y: last[1] - 9, 'text-anchor': 'end', class: 'value-label' }, svg).textContent = fmt(s.values[pts.lastIndexOf(last)], d, true);
                }
            });
            const hit = el('rect', { x: left, y: top, width: plotW, height: plotH, class: 'hit' }, svg);
            hit.addEventListener('mousemove', e => {
                const r = svg.getBoundingClientRect();
                const x = (e.clientX - r.left) * (W / r.width);
                const i = Math.max(0, Math.min(n - 1, Math.floor((x - left) / band)));
                const cx = left + band * i + band / 2;
                cross.setAttribute('x1', cx); cross.setAttribute('x2', cx); cross.setAttribute('visibility', 'visible');
                showTip(e, tipHtml(i));
            });
            hit.addEventListener('mouseleave', () => { cross.setAttribute('visibility', 'hidden'); hideTip(); });
            return;
        }

        // Cột: nhóm theo nhãn, mỗi cột ≤ 24px, khe 2px giữa các cột trong nhóm.
        const ns = d.series.length;
        const barW = Math.max(3, Math.min(24, (band * 0.72 - 2 * (ns - 1)) / ns));
        d.labels.forEach((lab, i) => {
            const grp = el('g', { class: 'band' }, svg);
            const x0 = left + band * i + (band - (barW * ns + 2 * (ns - 1))) / 2;
            d.series.forEach((s, k) => {
                const v = s.values[i] ?? 0;
                const y = ys(Math.max(v, 0)), h = Math.abs(ys(v) - ys(0));
                el('path', { d: roundedBar(x0 + k * (barW + 2), y, barW, h, 4, false), fill: seriesColor(k), class: 'mark' }, grp);
            });
            const hit = el('rect', { x: left + band * i, y: top, width: band, height: plotH, class: 'hit' }, grp);
            hit.addEventListener('mousemove', e => showTip(e, tipHtml(i)));
            hit.addEventListener('mouseleave', hideTip);
        });
    }
    window.cwDrawChart = drawChart;
    const charts = document.querySelectorAll('.cw-chart');
    charts.forEach(drawChart);
    if (charts.length && 'ResizeObserver' in window) {
        let timer;
        const ro = new ResizeObserver(entries => {
            clearTimeout(timer);
            timer = setTimeout(() => entries.forEach(en => drawChart(en.target)), 120);
        });
        charts.forEach(c => ro.observe(c));
    }
    matchMedia('(prefers-color-scheme: dark)').addEventListener?.('change', ev => {
        if (html.dataset.themePref === 'auto') { html.dataset.bsTheme = ev.matches ? 'dark' : 'light'; charts.forEach(drawChart); }
    });

    // ───────────── Dashboard: kéo thả + đổi độ rộng widget ─────────────
    const dash = document.querySelector('[data-dashboard]');
    if (dash && dash.classList.contains('dash-edit')) {
        let dragging = null;
        const cols = () => [...dash.querySelectorAll('[data-widget]')];
        cols().forEach(c => {
            c.draggable = true;
            c.addEventListener('dragstart', e => { dragging = c; c.classList.add('dragging'); e.dataTransfer.effectAllowed = 'move'; });
            c.addEventListener('dragend', () => { c.classList.remove('dragging'); cols().forEach(x => x.classList.remove('drop-target')); dragging = null; });
            c.addEventListener('dragover', e => { if (dragging && dragging !== c) { e.preventDefault(); c.classList.add('drop-target'); } });
            c.addEventListener('dragleave', () => c.classList.remove('drop-target'));
            c.addEventListener('drop', e => {
                e.preventDefault(); c.classList.remove('drop-target');
                if (!dragging || dragging === c) return;
                const list = cols();
                if (list.indexOf(dragging) < list.indexOf(c)) c.after(dragging); else c.before(dragging);
                markDirty();
            });
            c.querySelector('[data-width]')?.addEventListener('change', e => {
                c.className = c.className.replace(/col-lg-\d+/, 'col-lg-' + e.target.value);
                c.dataset.width = e.target.value;
                markDirty();
                setTimeout(() => c.querySelectorAll('.cw-chart').forEach(drawChart), 50);
            });
        });
        const saveBtn = document.querySelector('[data-save-layout]');
        function markDirty() { saveBtn?.classList.remove('d-none'); }
        saveBtn?.addEventListener('click', async () => {
            const items = cols().map(c => ({ id: +c.dataset.widget, width: +c.dataset.width }));
            saveBtn.disabled = true;
            const res = await fetch('/Home/SaveLayout', {
                method: 'POST', headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token() },
                body: JSON.stringify(items)
            });
            saveBtn.disabled = false;
            if (res.ok) location.href = '/?edit=true'; else alert(t('Không lưu được bố cục.', 'Could not save the layout.'));
        });
    }

    // Báo cáo động: điền tên cột từ dataset đã chọn (gợi ý).
    document.querySelectorAll('[data-fill]').forEach(btn => btn.addEventListener('click', () => {
        const target = document.getElementById(btn.dataset.fill);
        if (target) { target.value = btn.dataset.value; target.dispatchEvent(new Event('change')); }
    }));
})();
