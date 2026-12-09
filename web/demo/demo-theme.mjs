const language = navigator.language.toLowerCase();
const home = document.createElement("a");
home.href = "index.html";
home.textContent = language.startsWith("zh") ? "演示首页" : language.startsWith("es") ? "Inicio" : "Demo home";
document.body.prepend(home);
try {
  if (localStorage.getItem("mauih5shell-theme") === "dark") {
    document.documentElement.dataset.theme = "dark";
  }
} catch {
  // The page remains usable when browser storage is disabled.
}
