import { afterNextRender, booleanAttribute, Directive, ElementRef, inject, input } from '@angular/core';

@Directive({
  selector: '[appAutofocus]',
})
export class Autofocus {
  readonly enabled = input(true, { alias: 'appAutofocus', transform: booleanAttribute });

  constructor() {
    const element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    afterNextRender({
      earlyRead: () => {
        const { activeElement, body } = element.ownerDocument;
        return this.enabled() && element.isConnected && (!activeElement || activeElement === body);
      },
      write: (shouldFocus) => {
        if (shouldFocus) element.focus({ preventScroll: true });
      },
    });
  }
}
