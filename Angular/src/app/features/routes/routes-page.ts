import { ActionDialog } from '../../shared/action-dialog';
import { ConfirmDialog } from '../../shared/confirm-dialog';
import { DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, effect, inject, input, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { map, Observable } from 'rxjs';
import { permissionsFrom } from '../../core/auth/auth-guard';
import { AuthSession } from '../../core/auth/auth-session';
import { PageHeading } from '../../shared/page-heading/page-heading';
import { ShareLink } from '../../shared/share-link';
import { CollaborationApi, CommentPath } from '../collaboration/collaboration-api';
import { CommentsPanel } from '../collaboration/comments-panel';
import { parseTripId } from '../trips/trip-id';
import { TripItinerary } from '../trips/trip-itinerary/trip-itinerary';
import { StopForm } from '../trips/trip-itinerary/stop-form';
import { tripRequestMessages } from '../trips/trip-request-messages';
import { StopWriteDto } from '../trips/trips';
import { PlannerRoute, RoutePoint, RoutesApi } from './routes-api';

@Component({
  selector: 'app-routes-page',
  imports: [
    ActionDialog,
    ConfirmDialog,
    DatePipe,
    PageHeading,
    RouterLink,
    ReactiveFormsModule,
    StopForm,
    TripItinerary,
    CommentsPanel,
    ShareLink,
  ],
  templateUrl: './routes-page.html',
  styleUrl: './routes-page.css',
})
export class RoutesPage {
  readonly routeId = input<string>();
  private readonly api = inject(RoutesApi);
  private readonly collaboration = inject(CollaborationApi);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly permissions = toSignal(
    inject(AuthSession)
      .token()
      .pipe(map((token) => (token ? permissionsFrom(token) : new Set<string>()))),
    { initialValue: new Set<string>() },
  );
  protected readonly id = computed(() => parseTripId(this.routeId()));
  protected readonly list = rxResource({
    params: () => (this.routeId() === undefined ? true : undefined),
    stream: () => this.api.list(),
  });
  protected readonly route = rxResource({
    params: () => this.id() ?? undefined,
    stream: ({ params }) => this.api.get(params),
  });
  protected readonly account = rxResource({
    params: () => this.id() ?? undefined,
    stream: () => this.collaboration.accountId(),
  });
  protected readonly members = rxResource({
    params: () => (this.route.hasValue() ? (this.route.value().tripId ?? undefined) : undefined),
    stream: ({ params }) => this.collaboration.members(params),
  });

  protected readonly owns = computed(
    () =>
      this.route.hasValue() &&
      this.account.hasValue() &&
      this.account.value() === this.route.value().ownerId,
  );
  protected readonly canEdit = computed(
    () =>
      this.owns() ||
      (this.members.hasValue() &&
        this.account.hasValue() &&
        this.members.value().some((member) => member.userId === this.account.value() && member.role === 'Participant')),
  );

  protected readonly canCopy = computed(
    () =>
      this.account.hasValue() &&
      this.account.value() !== null &&
      this.permissions().has('create:routes') &&
      this.permissions().has('read:itinerary'),
  );
  protected readonly canEditTemplatePoints = computed(
    () => this.owns() && this.permissions().has('read:itinerary'),
  );

  protected readonly pending = signal(false);
  protected readonly errors = signal<string[]>([]);
  protected readonly notice = signal('');
  protected readonly editor = signal<'create' | 'edit' | null>(null);
  protected readonly copying = signal(false);
  protected readonly changingVisibility = signal(false);
  protected readonly confirmRoute = signal(false);
  protected readonly pointEditor = signal<'new' | RoutePoint | null>(null);
  protected readonly confirmPoint = signal<RoutePoint | null>(null);
  protected readonly activeComments = signal<'route' | number | null>(null);
  protected readonly sharing = signal<{ link: string; isShared: boolean } | null>(null);
  protected readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(150)]],
    description: ['', Validators.maxLength(2000)],
  });
  protected readonly initialPoint = computed(() => {
    const point = this.pointEditor();
    return point === 'new' ? null : point;
  });

  constructor() {
    effect(() => {
      this.routeId();
      this.editor.set(null);
      this.pointEditor.set(null);
      this.confirmRoute.set(false);
      this.copying.set(false);
      this.changingVisibility.set(false);
      this.confirmPoint.set(null);
      this.activeComments.set(null);
      this.sharing.set(null);
      this.notice.set('');
      this.errors.set([]);
    });
  }

  protected openEditor(route?: PlannerRoute) {
    if (route ? !this.canEdit() : !this.permissions().has('create:routes')) return;
    this.errors.set([]);
    this.form.reset({ name: route?.name ?? '', description: route?.description ?? '' });
    this.editor.set(route ? 'edit' : 'create');
  }

  protected routeComments(routeId: number): CommentPath {
    return `/routes/${routeId}/comments`;
  }

  protected pointComments(route: PlannerRoute, point: RoutePoint): CommentPath {
    return route.tripId == null
      ? `/routes/${route.routeId}/points/${point.routePointId}/comments`
      : `/trips/${route.tripId}/itinerary/${point.routePointId}/comments`;
  }

  protected saveRoute() {
    this.form.markAllAsTouched();
    const data = this.form.getRawValue();
    if (this.pending() || this.form.invalid || !data.name.trim()) return;
    const body = { name: data.name.trim(), description: data.description.trim() || null };
    if (this.editor() === 'create' && this.permissions().has('create:routes')) {
      this.mutate(this.api.create(body), (route) => {
        this.editor.set(null);
        void this.router.navigate(['/routes', route.routeId]);
      });
    } else if (this.id() && this.editor() === 'edit' && this.canEdit()) {
      this.mutate(
        this.api.update(this.id()!, body),
        () => {
          this.editor.set(null);
          this.route.reload();
        },
        'Маршрут збережено.',
      );
    }
  }

  protected copyRoute(route: PlannerRoute) {
    if (this.pending() || !this.canCopy()) return;
    this.mutate(this.api.copy(route.routeId), (copy) => {
      this.copying.set(false);
      void this.router.navigate(['/routes', copy.routeId], {
        state: { copiedRoute: copy.routeId },
      });
    });
  }

  protected readonly copiedRoute = computed(() => {
    const navigation = this.router.lastSuccessfulNavigation();
    return navigation?.extras.state?.['copiedRoute'] === this.id();
  });

  protected savePoint(data: StopWriteDto) {
    const current = this.pointEditor();
    if (!current || !this.route.hasValue() || this.pending() || !this.canEditTemplatePoints())
      return;
    const route = this.route.value();
    if (route.tripId != null) return;
    const sequence =
      current === 'new'
        ? Math.max(-1, ...route.points.map((point) => point.sequence)) + 1
        : current.sequence;
    this.savePoints(route, [
      ...route.points.filter((point) => point.sequence !== sequence).map(this.pointBody),
      { ...data, sequence },
    ]);
  }

  protected removePoint(point: RoutePoint) {
    if (!this.route.hasValue() || !this.canEditTemplatePoints() || this.pending()) return;
    const route = this.route.value();
    if (route.tripId != null) return;
    this.savePoints(
      route,
      route.points.filter((item) => item.routePointId !== point.routePointId).map(this.pointBody),
    );
  }

  protected share(route: PlannerRoute, isShared?: boolean) {
    if (this.pending() || !this.permissions().has('share:routes')) return;
    if (isShared !== undefined && (!this.owns() || route.tripId != null)) return;
    this.mutate(this.api.share(route.routeId, isShared), (result) => {
      this.sharing.set({
        link: new URL(`routes/${result.routeId}`, document.baseURI).href,
        isShared: result.isShared,
      });
      if (isShared !== undefined) {
        this.changingVisibility.set(false);
        this.route.reload();
      }
    });
  }

  protected remove(route: PlannerRoute) {
    if (this.pending() || !this.owns()) return;
    this.mutate(this.api.remove(route.routeId), () => {
      this.confirmRoute.set(false);
      void this.router.navigate(['/routes']);
    });
  }

  private savePoints(route: PlannerRoute, points: (StopWriteDto & { sequence: number })[]) {
    this.mutate(
      this.api.update(route.routeId, { name: route.name, description: route.description, points }),
      () => {
        this.pointEditor.set(null);
        this.confirmPoint.set(null);
        this.route.reload();
      },
      'Точки маршруту оновлено.',
    );
  }

  private pointBody(point: RoutePoint) {
    const {
      sequence,
      itineraryItemTypeId,
      title,
      description,
      startDateTime,
      endDateTime,
      address,
      latitude,
      longitude,
    } = point;
    return {
      sequence,
      itineraryItemTypeId,
      title,
      description,
      startDateTime,
      endDateTime,
      address,
      latitude,
      longitude,
    };
  }

  private mutate<T>(request: Observable<T>, done: (result: T) => void, notice = '') {
    const current = this.routeId();
    this.pending.set(true);
    this.errors.set([]);
    this.notice.set('');
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (result) => {
        this.pending.set(false);
        if (this.routeId() !== current) return;
        this.notice.set(notice);
        done(result);
      },
      error: (error: unknown) => {
        this.pending.set(false);
        if (this.routeId() === current)
          this.errors.set(tripRequestMessages(error, 'Не вдалося змінити маршрут.'));
      },
    });
  }
}
