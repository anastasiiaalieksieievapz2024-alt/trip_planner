import { afterNextRender, Component, DestroyRef, DOCUMENT, ElementRef, inject, input, output, viewChild } from '@angular/core';

@Component({
  selector: 'app-action-dialog',
  template: `
    <dialog #dialog class="action-dialog" [class.wide]="wide()" [attr.aria-label]="title()"
      (cancel)="cancel($event)">
      <header>
        <h2>{{ title() }}</h2>
        <button type="button" class="button--secondary close" aria-label="Закрити"
          [disabled]="busy()" (click)="dismissed.emit()">×</button>
      </header>
      <div class="content" [attr.aria-busy]="busy() || null">
        <ng-content />
        @for (error of errors(); track $index) {
          <p class="notice notice--error" role="alert">{{ error }}</p>
        }
      </div>
    </dialog>
  `,
  styleUrl: './action-dialog.css',
})
export class ActionDialog {
  readonly title = input.required<string>();
  readonly busy = input(false);
  readonly wide = input(false);
  readonly errors = input<readonly string[]>([]);
  readonly dismissed = output<void>();
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  constructor() {
    const destroyRef = inject(DestroyRef);
    const opener = inject(DOCUMENT).activeElement;
    afterNextRender(() => {
      const dialog = this.dialog().nativeElement;
      dialog.showModal();
      destroyRef.onDestroy(() => {
        dialog.close();
        const active = dialog.ownerDocument.activeElement;
        if (opener instanceof HTMLElement && opener.isConnected &&
            (active === dialog.ownerDocument.body || dialog.contains(active))) {
          opener.focus();
        }
      });
    });
  }

  protected cancel(event: Event) {
    event.preventDefault();
    if (!this.busy()) this.dismissed.emit();
  }
}
