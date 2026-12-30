// Tells a component about a press anywhere outside its element, so it can close what it opened.
export function watch(element, component) {
    const press = event => {
        if (!element.contains(event.target)) component.invokeMethodAsync('CloseTooltip');
    };
    document.addEventListener('pointerdown', press, true);
    return { dispose: () => document.removeEventListener('pointerdown', press, true) };
}
