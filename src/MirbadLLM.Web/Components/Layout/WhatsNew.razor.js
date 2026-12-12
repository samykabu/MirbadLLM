// What's new (WhatsNew.razor): the Help menu's entry carries data-whatsnew-open (BUILD-PHASE1.md, contract 3) and
// is static markup, so the click is heard here and handed to the notice, which shows itself again.
let owner = 0;
let onClick = null;

export function listen(dotnet, id) {
    if (onClick) {
        document.removeEventListener("click", onClick);
    }

    owner = id;
    onClick = (event) => {
        const hook = event.target instanceof Element ? event.target.closest("[data-whatsnew-open]") : null;
        if (hook) {
            dotnet.invokeMethodAsync("ShowAgainAsync");
        }
    };
    document.addEventListener("click", onClick);
}

// Only the notice that listens may stop the listening: after a navigation a new one can be in place already.
export function stop(id) {
    if (onClick && owner === id) {
        document.removeEventListener("click", onClick);
        onClick = null;
    }
}

// Every notice above the page (".c-notices": the banners, this notice, a tip): when one goes away (Dismiss, Got it, a
// job that stopped, a takeover that is done) it takes the button that had the focus with it, and the browser would
// start the next Tab at the top bar. The page takes the focus instead, so the keyboard stays where the operator was.
let focusInNotices = null;
document.addEventListener("focusin", (event) => {
    focusInNotices = event.target instanceof Element && event.target.closest(".c-notices") ? event.target : null;
});
// A dialog that closes counts too: its opener can be gone with the banner (a takeover that is done), and the focus
// is then left on nothing.
// The check waits one task: a closing dialog gives the focus back to its opener by itself, and while the browser is
// doing that the focus reads as nothing.
function pageTakesTheFocus() {
    if (focusInNotices && (!focusInNotices.isConnected || focusInNotices.closest("dialog:not([open])"))) {
        focusInNotices = null;
        const main = document.getElementById("main");
        if (main && (!document.activeElement || document.activeElement === document.body)) {
            main.focus({ preventScroll: true });
        }
    }
}
new MutationObserver(() => {
    if (focusInNotices) {
        setTimeout(pageTakesTheFocus, 0);
    }
}).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ["open"] });

// Got it, after Help opened the notice: the focus goes back to the Help button.
export function backToHelp() {
    const help = document.querySelector("[data-testid=help-toggle]");
    if (help) {
        help.focus();
    }
}
