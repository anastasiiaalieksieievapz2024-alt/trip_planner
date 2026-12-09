import { ActionDialog } from '../../shared/action-dialog';
import { ConfirmDialog } from '../../shared/confirm-dialog';
import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable } from 'rxjs';
import { initials } from '../trips/travel-ui';
import { tripRequestMessages } from '../trips/trip-request-messages';
import { CollaborationApi, Member } from './collaboration-api';

@Component({
  selector: 'app-members-panel',
  imports: [ActionDialog, ConfirmDialog, ReactiveFormsModule],
  templateUrl: './members-panel.html',
})
export class MembersPanel {
  readonly tripId = input.required<number>();
  readonly canManage = input(false);
  private readonly api = inject(CollaborationApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly members = rxResource({
    params: this.tripId,
    stream: ({ params }) => this.api.members(params),
  });
  protected readonly email = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.email, Validators.maxLength(254)],
  });
  protected readonly initials = initials;
  protected readonly role = new FormControl<'Participant' | 'Observer'>('Participant', {
    nonNullable: true,
  });
  protected readonly pending = signal(false);
  protected readonly message = signal('');
  protected readonly errors = signal<string[]>([]);
  protected readonly inviting = signal(false);
  protected readonly editing = signal<Member | null>(null);
  protected readonly removing = signal<Member | null>(null);

  protected openInvite() {
    this.email.reset();
    this.role.reset();
    this.errors.set([]);
    this.inviting.set(true);
  }

  protected edit(member: Member) {
    if (member.role === 'Owner') return;
    this.role.reset(member.role);
    this.errors.set([]);
    this.editing.set(member);
  }

  protected save(event: Event) {
    event.preventDefault();
    const member = this.editing();
    if (member) {
      this.saveRole(member);
      return;
    }
    this.email.setValue(this.email.value.trim());
    this.email.markAsTouched();
    if (!this.canManage() || this.pending() || this.email.invalid) return;
    this.mutate(
      this.api.addMember(this.tripId(), this.email.value, this.role.value),
      'Учасника додано.',
      () => this.inviting.set(false),
    );
  }

  private saveRole(member: Member) {
    const role = this.role.value;
    if (!this.canManage() || this.pending() || member.role === 'Owner' || member.role === role) return;
    this.mutate(
      this.api.updateMemberRole(this.tripId(), member.userId, role),
      'Права учасника оновлено.',
      () => this.editing.set(null),
    );
  }

  protected remove(member: Member) {
    if (!this.canManage() || this.pending() || member.role === 'Owner') return;
    this.mutate(this.api.removeMember(this.tripId(), member.userId), 'Учасника видалено.', () =>
      this.removing.set(null),
    );
  }

  private mutate(request: Observable<unknown>, success: string, reset: () => void) {
    this.pending.set(true);
    this.errors.set([]);
    this.message.set('');
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.pending.set(false);
        reset();
        this.message.set(success);
        this.members.reload();
      },
      error: (error: unknown) => {
        this.pending.set(false);
        this.errors.set(tripRequestMessages(error, 'Не вдалося змінити список учасників.'));
      },
    });
  }
}
