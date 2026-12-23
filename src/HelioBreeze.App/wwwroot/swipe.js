// The WebView handles dragging and snapping. Blazor's NavLinks own the route and selection.
customElements.define('app-pager', class extends HTMLElement {
    connectedCallback() {
        this.frame = requestAnimationFrame(() => {
            const nav = document.querySelector('[data-swipe-tabs]');
            const tabs = [...nav.querySelectorAll('a')];
            const selected = () => tabs.findIndex(tab => tab.classList.contains('active'));
            const show = animate => {
                const index = selected();
                if (index < 0) return;
                [...this.children].forEach((page, i) => page.inert = i !== index);
                const smooth = animate && !matchMedia('(prefers-reduced-motion: reduce)').matches;
                this.scrollTo({ left: index * this.clientWidth, behavior: smooth ? 'smooth' : 'auto' });
            };

            this.selection = new MutationObserver(() => show(true));
            this.selection.observe(nav, { subtree: true, attributes: true, attributeFilter: ['class'] });
            this.size = new ResizeObserver(() => show(false));
            this.size.observe(this);
            show(false);

            const settled = () => {
                const index = Math.round(this.scrollLeft / this.clientWidth);
                if (index !== selected() && Math.abs(this.scrollLeft - index * this.clientWidth) < 1)
                    tabs[index]?.click();
            };
            if ('onscrollend' in this) {
                this.onscrollend = settled;
            } else {
                // Older WebKit versions have no scrollend event.
                this.onscroll = () => {
                    clearTimeout(this.timer);
                    this.timer = setTimeout(settled, 120);
                };
            }
        });
    }

    disconnectedCallback() {
        cancelAnimationFrame(this.frame);
        clearTimeout(this.timer);
        this.selection?.disconnect();
        this.size?.disconnect();
        this.onscroll = this.onscrollend = null;
    }
});
