(() => {
  if (window.__snapstashCleanup) {
    window.__snapstashCleanup();
    return;
  }

  const root = document.createElement('div');
  root.id = 'snapstash-overlay-root';

  const selectionBox = document.createElement('div');
  selectionBox.id = 'snapstash-selection-box';

  const dimBadge = document.createElement('div');
  dimBadge.id = 'snapstash-dim-badge';

  const hintBar = document.createElement('div');
  hintBar.id = 'snapstash-hint-bar';
  hintBar.innerHTML =
    '<span class="snapstash-dot"></span><span>Drag to snip region</span><kbd>Esc</kbd><span>to cancel</span>';

  root.appendChild(selectionBox);
  root.appendChild(dimBadge);
  root.appendChild(hintBar);
  document.documentElement.appendChild(root);

  let isDragging = false;
  let startX = 0;
  let startY = 0;
  let currentRect = null;

  function nextFrame() {
    return new Promise((resolve) => requestAnimationFrame(() => resolve()));
  }

  function showPageToast(message) {
    const existing = document.getElementById('snapstash-page-toast');
    if (existing) existing.remove();

    const toast = document.createElement('div');
    toast.id = 'snapstash-page-toast';
    const dot = document.createElement('span');
    dot.className = 'snapstash-toast-dot';
    const text = document.createElement('span');
    text.textContent = message;
    toast.appendChild(dot);
    toast.appendChild(text);
    document.documentElement.appendChild(toast);

    requestAnimationFrame(() => {
      toast.classList.add('visible');
    });

    setTimeout(() => {
      toast.classList.remove('visible');
      setTimeout(() => toast.remove(), 220);
    }, 2400);
  }

  async function tryCopyPngDataUrl(pngDataUrl) {
    if (!pngDataUrl || !navigator.clipboard?.write || typeof ClipboardItem === 'undefined') {
      return false;
    }
    try {
      const res = await fetch(pngDataUrl);
      const blob = await res.blob();
      await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })]);
      return true;
    } catch {
      return false;
    }
  }

  function updateBox(x1, y1, x2, y2) {
    const left = Math.max(0, Math.min(x1, x2));
    const top = Math.max(0, Math.min(y1, y2));
    const right = Math.min(window.innerWidth, Math.max(x1, x2));
    const bottom = Math.min(window.innerHeight, Math.max(y1, y2));
    const width = Math.round(right - left);
    const height = Math.round(bottom - top);

    currentRect = { x: left, y: top, width, height };

    selectionBox.style.display = 'block';
    selectionBox.style.left = `${left}px`;
    selectionBox.style.top = `${top}px`;
    selectionBox.style.width = `${width}px`;
    selectionBox.style.height = `${height}px`;

    dimBadge.style.display = 'block';
    dimBadge.textContent = `${width} × ${height}`;
    const badgeTop = top > 32 ? top - 28 : Math.min(window.innerHeight - 28, bottom + 8);
    const badgeLeft = Math.min(window.innerWidth - 96, Math.max(8, left));
    dimBadge.style.left = `${badgeLeft}px`;
    dimBadge.style.top = `${badgeTop}px`;
  }

  function cleanup() {
    window.removeEventListener('keydown', onKeyDown, true);
    root.removeEventListener('pointerdown', onPointerDown);
    root.removeEventListener('pointermove', onPointerMove);
    root.removeEventListener('pointerup', onPointerUp);
    root.removeEventListener('contextmenu', onContextMenu);
    root.remove();
    delete window.__snapstashCleanup;
  }

  window.__snapstashCleanup = cleanup;

  function onKeyDown(e) {
    if (e.key === 'Escape') {
      e.preventDefault();
      e.stopPropagation();
      cleanup();
    }
  }

  function onContextMenu(e) {
    e.preventDefault();
    cleanup();
  }

  function onPointerDown(e) {
    if (e.button !== 0) return;
    e.preventDefault();
    isDragging = true;
    startX = e.clientX;
    startY = e.clientY;
    root.classList.add('dragging');
    hintBar.style.display = 'none';
    root.setPointerCapture(e.pointerId);
    updateBox(startX, startY, startX, startY);
  }

  function onPointerMove(e) {
    if (!isDragging) return;
    e.preventDefault();
    updateBox(startX, startY, e.clientX, e.clientY);
  }

  async function onPointerUp(e) {
    if (!isDragging) return;
    isDragging = false;
    e.preventDefault();
    updateBox(startX, startY, e.clientX, e.clientY);
    const rect = currentRect;
    cleanup();

    if (!rect || rect.width < 8 || rect.height < 8) {
      showPageToast('Snip cancelled (selection too small)');
      return;
    }

    // Wait two frames so the compositor paints without any overlay tint or border.
    await nextFrame();
    await nextFrame();

    try {
      const response = await chrome.runtime.sendMessage({
        type: 'CAPTURE_CROP',
        rect: {
          x: rect.x,
          y: rect.y,
          width: rect.width,
          height: rect.height,
          dpr: window.devicePixelRatio || 1
        }
      });

      if (response?.ok) {
        let copied = false;
        if (response.autoCopy && response.pngDataUrl) {
          copied = await tryCopyPngDataUrl(response.pngDataUrl);
        }
        const dims = `${response.width}×${response.height}`;
        showPageToast(
          copied
            ? `Snip saved (${dims}) • Copied to clipboard`
            : `Snip saved (${dims}) to SnapStash`
        );
      } else {
        showPageToast(response?.error || 'Could not capture screenshot');
      }
    } catch (err) {
      showPageToast('SnapStash capture failed');
    }
  }

  window.addEventListener('keydown', onKeyDown, true);
  root.addEventListener('pointerdown', onPointerDown);
  root.addEventListener('pointermove', onPointerMove);
  root.addEventListener('pointerup', onPointerUp);
  root.addEventListener('contextmenu', onContextMenu);
})();
