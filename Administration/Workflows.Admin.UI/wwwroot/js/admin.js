(() => {
    const toggle = document.getElementById("autoRefresh");
    if (!toggle) return;

    const key = "workflows.refresh." + location.pathname;
    document.getElementById("refresh").addEventListener("click", () => location.reload());
    toggle.checked = sessionStorage.getItem(key) === "true";
    toggle.addEventListener("change", () => sessionStorage.setItem(key, toggle.checked));

    // Pause polling when an operator starts editing a filter or command.
    document.addEventListener("input", event => {
        if (event.target.closest("form")) {
            toggle.checked = false;
            sessionStorage.removeItem(key);
        }
    });
    setInterval(() => {
        if (toggle.checked && !document.hidden && !document.activeElement.closest("form")) location.reload();
    }, 30000);
})();
