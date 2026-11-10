// Compact Video Creator navigation, persisted per browser profile.
(() => {
  const style = document.createElement('style');
  style.textContent = `
    .studio-sidebar{transition:padding .18s ease,opacity .18s ease}
    #studio-sidebar-toggle{position:fixed;z-index:75;top:15px;left:200px;width:36px;height:34px;display:grid;place-items:center;border:1px solid #c6d9cc;border-radius:9px;background:#fff;color:#174f39;box-shadow:0 3px 12px #174f3914;font-size:20px;line-height:1;padding:0}
    body.studio-sidebar-collapsed .studio{grid-template-columns:0 minmax(0,1fr)}
    body.studio-sidebar-collapsed .studio-sidebar{padding:0;opacity:0;visibility:hidden;overflow:hidden;pointer-events:none;border:0}
    body.studio-sidebar-collapsed .studio-content{padding-left:54px}
    body.studio-sidebar-collapsed #studio-sidebar-toggle{left:11px}
    @media(max-width:620px){#studio-sidebar-toggle{top:12px;left:12px}body.studio-sidebar-collapsed .studio-sidebar{display:none}body.studio-sidebar-collapsed .studio-content{padding-left:47px}}
  `;
  document.head.append(style);
  const button = document.createElement('button'); button.id = 'studio-sidebar-toggle'; button.type = 'button'; button.setAttribute('aria-controls','guided-studio');
  document.body.append(button);
  function setCollapsed(value) {
    document.body.classList.toggle('studio-sidebar-collapsed',value);
    button.textContent = value ? '☰' : '‹';
    button.setAttribute('aria-label',value ? 'Show sidebar' : 'Hide sidebar');
    button.setAttribute('aria-expanded',String(!value));
    button.title = value ? 'Show sidebar (Ctrl+B)' : 'Hide sidebar (Ctrl+B)';
    localStorage.setItem('ravix.creator.sidebar.collapsed',value ? '1' : '0');
  }
  setCollapsed(localStorage.getItem('ravix.creator.sidebar.collapsed') === '1');
  button.onclick = () => setCollapsed(!document.body.classList.contains('studio-sidebar-collapsed'));
  document.addEventListener('keydown', e => { if (e.ctrlKey && e.key.toLowerCase() === 'b' && !e.altKey && !e.metaKey) { e.preventDefault(); button.click(); } });
})();
