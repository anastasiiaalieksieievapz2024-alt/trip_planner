import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Autofocus } from './autofocus';

@Component({
  imports: [Autofocus],
  template: `
    <button type="button">Інша дія</button>
    @if (showInput()) {
      <label>Назва <input appAutofocus /></label>
    }
  `,
})
class AutofocusHost {
  readonly showInput = signal(false);
}

describe('Autofocus', () => {
  it('preserves an existing keyboard focus when the input appears', async () => {
    const fixture = TestBed.createComponent(AutofocusHost);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    const button = host.querySelector<HTMLButtonElement>('button')!;
    button.focus();

    fixture.componentInstance.showInput.set(true);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(host.querySelector('input')).not.toBeNull();
    expect(host.ownerDocument.activeElement).toBe(button);
  });
});
