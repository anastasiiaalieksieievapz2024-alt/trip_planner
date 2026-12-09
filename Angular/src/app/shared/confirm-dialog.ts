import { Component, input, output } from '@angular/core';
import { ActionDialog } from './action-dialog';

@Component({
  selector: 'app-confirm-dialog',
  imports: [ActionDialog],
  template: `
    <app-action-dialog [title]="title()" [busy]="busy()" [errors]="errors()"
      (dismissed)="dismissed.emit()">
      <p class="question">{{ message() }}</p>
      <div class="actions">
        <button type="button" class="button--secondary" autofocus [disabled]="busy()"
          (click)="dismissed.emit()">Скасувати</button>
        <button type="button" [class.button--danger]="danger()" [disabled]="busy()"
          (click)="confirmed.emit()">{{ busy() ? 'Зачекайте…' : confirmLabel() }}</button>
      </div>
    </app-action-dialog>
  `,
  styles: '.question { margin-top: 0; overflow-wrap: anywhere; }',
})
export class ConfirmDialog {
  readonly title = input.required<string>();
  readonly message = input.required<string>();
  readonly confirmLabel = input('Підтвердити');
  readonly busy = input(false);
  readonly danger = input(false);
  readonly errors = input<readonly string[]>([]);
  readonly confirmed = output<void>();
  readonly dismissed = output<void>();
}
