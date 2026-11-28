(() => {
  const root = document.documentElement;
  const toggle = document.querySelector('.theme-toggle');
  const navToggle = document.querySelector('.nav-toggle');
  const nav = document.querySelector('#site-nav');

  function updateThemeLabel() {
    if (toggle) toggle.setAttribute('aria-label', root.dataset.theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode');
  }
  updateThemeLabel();
  toggle?.addEventListener('click', () => {
    const next = root.dataset.theme === 'dark' ? 'light' : 'dark';
    root.dataset.theme = next;
    try { localStorage.setItem('vnb-theme', next); } catch (_) { }
    updateThemeLabel();
  });

  navToggle?.addEventListener('click', () => {
    if (!nav) return;
    const open = nav.classList.toggle('is-open');
    navToggle.setAttribute('aria-expanded', String(open));
  });
  nav?.querySelectorAll('a').forEach(a => a.addEventListener('click', () => {
    nav.classList.remove('is-open');
    navToggle?.setAttribute('aria-expanded', 'false');
  }));

  // The site culture may be English even when an individual post is Persian.
  // Scope detection to post/article content, leaving navigation and code LTR.
  const persian = /[\u0600-\u06FF]/;
  document.querySelectorAll('[data-auto-direction]').forEach(el => {
    const title = el.querySelector('.article-title, .post-row-title');
    if (title && persian.test(title.textContent || '')) {
      el.setAttribute('dir', 'rtl');
      el.setAttribute('lang', 'fa');
    }
  });

  // Progressive enhancement: accessible copy controls for fenced code blocks.
  document.querySelectorAll('.prose pre').forEach(pre => {
    const code = pre.querySelector('code');
    if (!code || !navigator.clipboard) return;
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'code-copy';
    button.textContent = 'Copy';
    button.setAttribute('aria-label', 'Copy code to clipboard');
    button.addEventListener('click', async () => {
      try {
        await navigator.clipboard.writeText(code.textContent || '');
        button.textContent = 'Copied';
      } catch (_) {
        button.textContent = 'Unable to copy';
      }
      window.setTimeout(() => { button.textContent = 'Copy'; }, 1600);
    });
    pre.appendChild(button);
  });

  // Highlight the current exact URL in the main menu.
  const here = location.pathname.replace(/\/$/, '') || '/';
  document.querySelectorAll('.primary-nav a[href]').forEach(link => {
    try {
      const url = new URL(link.href, location.href);
      const path = url.pathname.replace(/\/$/, '') || '/';
      if (url.origin === location.origin && path === here) link.setAttribute('aria-current', 'page');
    } catch (_) { }
  });
})();
