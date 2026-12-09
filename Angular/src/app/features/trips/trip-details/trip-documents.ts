import { ActionDialog } from '../../../shared/action-dialog';
import { ConfirmDialog } from '../../../shared/confirm-dialog';
import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, input, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Observable } from 'rxjs';
import { canPreview, nonBlankValue, presentFile, readAttachment } from '../travel-ui';
import { tripRequestMessages } from '../trip-request-messages';
import { TripDocument, TripsService } from '../trips';

@Component({
  selector: 'app-trip-documents',
  imports: [ActionDialog, ConfirmDialog, DatePipe, ReactiveFormsModule],
  templateUrl: './trip-documents.html',
})
export class TripDocuments {
  readonly tripId = input.required<number>();
  private readonly api = inject(TripsService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly canPreview = canPreview;
  protected readonly docs = rxResource({
    params: this.tripId,
    stream: ({ params }) => this.api.documents(params),
  });
  protected readonly editing = signal<TripDocument | 'new' | null>(null);
  protected readonly readiness = signal<TripDocument | null>(null);
  protected readonly removing = signal<TripDocument | null>(null);
  protected readonly busy = signal(false);
  protected readonly reading = signal(false);
  protected readonly feedback = signal('');
  protected readonly errors = signal<string[]>([]);
  protected readonly attachment = signal<Awaited<ReturnType<typeof readAttachment>> | null>(null);
  protected readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', [Validators.required, nonBlankValue, Validators.maxLength(200)]],
    category: ['Особисті', [Validators.required, nonBlankValue, Validators.maxLength(50)]],
    required: [true],
    ready: [false],
    expiresOn: [''],
    removeFile: [false],
  });

  protected start(document: TripDocument | 'new') {
    this.editing.set(document);
    this.errors.set([]);
    this.attachment.set(null);
    this.form.reset(document === 'new' ? {} : { ...document, expiresOn: document.expiresOn ?? '' });
  }

  protected async attach(input: HTMLInputElement) {
    this.attachment.set(null);
    this.errors.set([]);
    const file = input.files?.[0];
    if (!file) return;
    this.reading.set(true);
    try {
      this.attachment.set(await readAttachment(file));
      this.form.controls.removeFile.setValue(false);
    } catch (error) {
      this.errors.set([(error as Error).message]);
      input.value = '';
    } finally {
      this.reading.set(false);
    }
  }

  protected expired(document: TripDocument) {
    return document.expiresOn !== null && new Date(`${document.expiresOn}T23:59:59`) < new Date();
  }

  protected save() {
    const editing = this.editing();
    this.form.markAllAsTouched();
    if (!editing || this.form.invalid || this.busy() || this.reading()) return;
    const value = this.form.getRawValue();
    const payload = { ...value, expiresOn: value.expiresOn || null, ...this.attachment() };
    this.mutate(
      this.api.saveDocument(this.tripId(), payload, editing === 'new' ? undefined : editing.id),
      'Документ збережено.',
    );
  }

  protected toggle(document: TripDocument) {
    this.mutate(
      this.api.saveDocument(this.tripId(), { ...document, ready: !document.ready }, document.id),
      'Готовність оновлено.',
    );
  }

  protected remove(document: TripDocument) {
    this.mutate(this.api.deleteDocument(this.tripId(), document.id), 'Документ видалено.');
  }

  protected open(document: TripDocument, preview: boolean) {
    if (!document.fileName) return;
    const fileName = document.fileName;
    this.api
      .file(this.tripId(), 'documents', document.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (blob) => presentFile(blob, fileName, preview),
        error: (error: unknown) =>
          this.errors.set(tripRequestMessages(error, 'Не вдалося отримати файл.')),
      });
  }

  private mutate(request: Observable<unknown>, message: string) {
    if (this.busy()) return;
    this.busy.set(true);
    this.errors.set([]);
    this.feedback.set('');
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.busy.set(false);
        this.editing.set(null);
        this.removing.set(null);
        this.readiness.set(null);
        this.feedback.set(message);
        this.docs.reload();
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.errors.set(tripRequestMessages(error, 'Не вдалося зберегти зміни до документів.'));
      },
    });
  }
}
