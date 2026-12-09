import { Component, input, signal } from '@angular/core';

@Component({
  selector: 'app-share-link',
  template: `
    <div class="workspace-form">
      <label>{{ label() }} <input #field type="url" [value]="url()" readonly /></label>
      <button class="button--secondary" type="button" (click)="copy(field)">
        Копіювати посилання
      </button>
      @if (message()) {
        <span role="status">{{ message() }}</span>
      }
    </div>
  `,
})
export class ShareLink {
  readonly label = input.required<string>();
  readonly url = input.required<string>();
  protected readonly message = signal('');

  protected async copy(field: HTMLInputElement) {
    try {
      await navigator.clipboard.writeText(field.value);
      this.message.set('Посилання скопійовано.');
    } catch {
      field.focus();
      field.select();
      this.message.set('Посилання виділено для копіювання.');
    }
  }
}
