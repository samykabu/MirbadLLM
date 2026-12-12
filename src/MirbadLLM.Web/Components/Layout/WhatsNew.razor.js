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

// Got it, after Help opened the notice: the focus goes back to the Help button.
export function backToHelp() {
    const help = document.querySelector("[data-testid=help-toggle]");
    if (help) {
        help.focus();
    }
}
