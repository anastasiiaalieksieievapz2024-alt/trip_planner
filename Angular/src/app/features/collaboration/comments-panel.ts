import { ActionDialog } from '../../shared/action-dialog';
import { ConfirmDialog } from '../../shared/confirm-dialog';
import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { map, Observable } from 'rxjs';
import { permissionsFrom } from '../../core/auth/auth-guard';
import { AuthSession } from '../../core/auth/auth-session';
import { tripRequestMessages } from '../trips/trip-request-messages';
import { CollaborationApi, Comment, CommentPath } from './collaboration-api';

@Component({
  selector: 'app-comments-panel',
  imports: [ActionDialog, ConfirmDialog, DatePipe],
  templateUrl: './comments-panel.html',
})
export class CommentsPanel {
  readonly path = input.required<CommentPath>();
  readonly canModerate = input(false);
  private readonly api = inject(CollaborationApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly claims = toSignal(
    inject(AuthSession)
      .token()
      .pipe(map((token) => (token ? permissionsFrom(token) : new Set<string>()))),
    { initialValue: new Set<string>() },
  );
  protected readonly account = rxResource({ stream: () => this.api.accountId() });
  protected readonly comments = rxResource({
    params: this.path,
    stream: ({ params }) => this.api.comments(params),
  });
  protected readonly composing = signal(false);
  protected readonly draft = signal('');
  protected readonly editing = signal<Comment | null>(null);
  protected readonly removing = signal<Comment | null>(null);
  protected readonly pending = signal(false);
  protected readonly errors = signal<string[]>([]);

  protected owns(comment: Comment): boolean {
    return (
      this.canModerate() || (this.account.hasValue() && this.account.value() === comment.userId)
    );
  }

  protected edit(comment: Comment | null) {
    this.composing.set(true);
    this.editing.set(comment);
    this.draft.set(comment?.content ?? '');
    this.errors.set([]);
  }

  protected clear() {
    this.composing.set(false);
    this.errors.set([]);
    this.editing.set(null);
    this.draft.set('');
  }

  protected save(event: Event) {
    event.preventDefault();
    const content = this.draft().trim();
    const comment = this.editing();
    if (!content || content.length > 2000 || this.pending()) return;
    if (comment && this.owns(comment) && this.claims().has('update:comments')) {
      this.mutate(this.api.updateComment(comment.commentId, content), () => this.clear());
    } else if (!comment && this.claims().has('create:comments')) {
      this.mutate(this.api.addComment(this.path(), content), () => this.clear());
    }
  }

  protected remove(comment: Comment) {
    if (this.pending() || !this.owns(comment) || !this.claims().has('delete:comments')) return;
    this.mutate(this.api.removeComment(comment.commentId), () => {
      if (this.editing()?.commentId === comment.commentId) this.clear();
      this.removing.set(null);
    });
  }

  private mutate(request: Observable<unknown>, reset: () => void) {
    this.pending.set(true);
    this.errors.set([]);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.pending.set(false);
        reset();
        this.comments.reload();
      },
      error: (error: unknown) => {
        this.pending.set(false);
        this.errors.set(tripRequestMessages(error, 'Не вдалося зберегти зміни коментаря.'));
      },
    });
  }
}
