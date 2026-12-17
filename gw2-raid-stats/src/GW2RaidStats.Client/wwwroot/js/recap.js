// Visual effects for the yearly recap: count-up numbers and confetti.
window.recapFx = (function () {
    const reducedMotion = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    function format(value, fmt) {
        switch (fmt) {
            case 'f1': return value.toFixed(1);
            case 'pct': return value.toFixed(1) + '%';
            case 'large':
                if (value >= 1e9) return (value / 1e9).toFixed(2) + 'B';
                if (value >= 1e6) return (value / 1e6).toFixed(1) + 'M';
                if (value >= 1e3) return (value / 1e3).toFixed(1) + 'K';
                return Math.round(value).toLocaleString();
            default: return Math.round(value).toLocaleString();
        }
    }

    // Animates every [data-count] element under root from 0 to its target value.
    function countUp(root) {
        const els = (root || document).querySelectorAll('[data-count]');
        els.forEach(el => {
            const target = parseFloat(el.dataset.count);
            const fmt = el.dataset.format || 'n0';
            const delay = parseInt(el.dataset.delay || '200', 10);
            const duration = parseInt(el.dataset.duration || '1400', 10);
            if (isNaN(target) || reducedMotion()) {
                el.textContent = format(target || 0, fmt);
                return;
            }
            el.textContent = format(0, fmt);
            const start = performance.now() + delay;
            const step = now => {
                if (!el.isConnected) return;
                const t = Math.min(1, Math.max(0, (now - start) / duration));
                const eased = t === 1 ? 1 : 1 - Math.pow(2, -10 * t); // easeOutExpo
                el.textContent = format(target * eased, fmt);
                if (t < 1) requestAnimationFrame(step);
            };
            requestAnimationFrame(step);
        });
    }

    // Fires a burst of confetti over the page. Cleans itself up when done.
    function confetti(options) {
        if (reducedMotion()) return;
        const opts = Object.assign({ count: 160, delay: 0, colors: null, duration: 3500 }, options || {});
        setTimeout(() => {
            const canvas = document.createElement('canvas');
            canvas.className = 'recap-confetti';
            // Inline so the overlay never depends on a (possibly cached) stylesheet: without
            // position:fixed the canvas lands below the page and adds scroll bars.
            Object.assign(canvas.style, {
                position: 'fixed', top: '0', left: '0', width: '100vw', height: '100vh',
                pointerEvents: 'none', zIndex: '9999'
            });
            canvas.width = window.innerWidth;
            canvas.height = window.innerHeight;
            // In fullscreen only the fullscreen element is drawn, so the overlay has to live inside it
            (document.fullscreenElement || document.body).appendChild(canvas);
            const ctx = canvas.getContext('2d');
            const colors = opts.colors || ['#f59e0b', '#ec4899', '#8b5cf6', '#22d3ee', '#10b981', '#f43f5e'];
            const pieces = Array.from({ length: opts.count }, () => ({
                x: canvas.width / 2 + (Math.random() - 0.5) * canvas.width * 0.4,
                y: canvas.height * 0.45,
                vx: (Math.random() - 0.5) * 16,
                vy: -Math.random() * 16 - 6,
                size: Math.random() * 7 + 4,
                rot: Math.random() * Math.PI,
                vr: (Math.random() - 0.5) * 0.3,
                color: colors[Math.floor(Math.random() * colors.length)]
            }));
            const startTime = performance.now();
            const frame = now => {
                const elapsed = now - startTime;
                ctx.clearRect(0, 0, canvas.width, canvas.height);
                ctx.globalAlpha = Math.max(0, 1 - elapsed / opts.duration);
                pieces.forEach(p => {
                    p.vy += 0.35;
                    p.vx *= 0.99;
                    p.x += p.vx;
                    p.y += p.vy;
                    p.rot += p.vr;
                    ctx.save();
                    ctx.translate(p.x, p.y);
                    ctx.rotate(p.rot);
                    ctx.fillStyle = p.color;
                    ctx.fillRect(-p.size / 2, -p.size / 4, p.size, p.size / 2);
                    ctx.restore();
                });
                if (elapsed < opts.duration) requestAnimationFrame(frame);
                else canvas.remove();
            };
            requestAnimationFrame(frame);
        }, opts.delay);
    }

    // Shows el fullscreen (hiding the site and browser chrome), or leaves fullscreen.
    function toggleFullscreen(el) {
        if (document.fullscreenElement) {
            document.exitFullscreen();
        } else if (el && el.requestFullscreen) {
            el.requestFullscreen().catch(() => { });
        }
    }

    // Subtitles: the line is split into short phrases, each shown for its share of the clip.
    // The voice reads at a steady pace, so a phrase's share is its length, plus a little for
    // the pause after a full stop or comma.
    function phrasesOf(text) {
        const sentences = text.match(/[^.!?]+[.!?]+["')]*|[^.!?]+$/g) || [text];
        const out = [];
        sentences.forEach(s => {
            s = s.trim();
            if (!s) return;
            if (s.length <= 90) { out.push(s); return; }
            // Long sentence: break at commas into chunks of up to ~90 characters
            let chunk = '';
            s.split(/(?<=,)\s+/).forEach(part => {
                if (chunk && (chunk + ' ' + part).length > 90) { out.push(chunk); chunk = part; }
                else chunk = chunk ? chunk + ' ' + part : part;
            });
            if (chunk) out.push(chunk);
        });
        return out;
    }

    function subtitleTimeline(text) {
        const phrases = phrasesOf(text);
        const weights = phrases.map(p => p.length + (/[.!?]["')]*$/.test(p) ? 14 : 6) + (p.match(/[,…:]/g) || []).length * 5);
        const total = weights.reduce((a, b) => a + b, 0) || 1;
        let acc = 0;
        return phrases.map((p, i) => { const start = acc / total; acc += weights[i]; return { text: p, start }; });
    }

    // Narration: one audio element reused for every clip (Safari only lets an element play
    // after a click, and keeps allowing it once it has). A token makes sure a clip that was
    // replaced by a newer one never reports "ended".
    const narration = (function () {
        const audio = new Audio();
        audio.preload = 'auto';
        let token = 0, timer = null;
        const preloader = new Audio();
        preloader.preload = 'auto';

        const subtitleEl = () => document.querySelector('.recap-subtitles');
        function showSubtitle(text) {
            const el = subtitleEl();
            if (!el) return;
            if (el.dataset.text === text) return;
            el.dataset.text = text;
            el.textContent = text;
            el.classList.toggle('visible', !!text);
        }

        function stop() {
            token++;
            clearTimeout(timer);
            audio.pause();
            audio.ontimeupdate = null;
            showSubtitle('');
        }

        // cues: [{ t: seconds, text }] measured from the recording; without them the line is
        // split and timed by length
        function play(url, dotNetRef, slide, delayMs, nextUrl, text, cues) {
            stop();
            const mine = token;
            const done = () => {
                if (mine !== token) return;
                showSubtitle('');
                dotNetRef.invokeMethodAsync('OnNarrationEnded', slide);
            };
            const timed = Array.isArray(cues) && cues.length > 0;
            const timeline = timed ? cues : (text ? subtitleTimeline(text) : []);
            timer = setTimeout(() => {
                if (mine !== token) return;
                audio.onended = done;
                audio.onerror = done;
                audio.ontimeupdate = () => {
                    if (mine !== token || !timeline.length || !audio.duration) return;
                    const at = timed ? audio.currentTime : audio.currentTime / audio.duration;
                    let current = timeline[0];
                    for (const t of timeline) { if ((timed ? t.t : t.start) <= at) current = t; else break; }
                    showSubtitle(current.text);
                };
                if (timeline.length) showSubtitle(timeline[0].text);
                audio.src = url;
                audio.play().catch(() => {
                    if (mine === token) dotNetRef.invokeMethodAsync('OnNarrationBlocked');
                });
                if (nextUrl) preloader.src = nextUrl;
            }, delayMs);
        }

        // Called straight from the click that turns narration on, so the browser allows audio
        function unlock() {
            audio.muted = true;
            audio.play().catch(() => { }).finally(() => { audio.pause(); audio.muted = false; });
        }

        return { play, stop, unlock };
    })();

    return { countUp, confetti, toggleFullscreen, narration };
})();
