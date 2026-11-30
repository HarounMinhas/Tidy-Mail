// Native modal behavior: focus containment, Escape and restoration without a CDN.
window.tidyMailDialog = {
    open(dialog) {
        if (!(dialog instanceof HTMLDialogElement) || !dialog.isConnected) return;
        if (!dialog.dataset.tmDialogInitialized) {
            dialog.addEventListener("cancel", event => event.preventDefault());
            dialog.dataset.tmDialogInitialized = "true";
        }
        if (!dialog.open) dialog.showModal();
    },
    close(dialog) {
        if (dialog instanceof HTMLDialogElement && dialog.open) dialog.close();
    }
};
