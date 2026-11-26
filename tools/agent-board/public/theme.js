// Applies the saved theme before the page paints, so there is no light/dark flash.
// Loaded as a classic (blocking) script in <head>; the toggle itself lives in app.js.
(function applySavedTheme() {
  try {
    var saved = localStorage.getItem('board:theme');
    if (saved === 'light' || saved === 'dark') {
      document.documentElement.dataset.theme = saved;
    }
  } catch (error) {
    // Storage can be unavailable (private mode); the system theme is used instead.
  }
})();
