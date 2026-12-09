import { inject, Service } from '@angular/core';
import { EMPTY, expand, map, reduce } from 'rxjs';
import { ApiClient } from '../../core/http/api-client';

export interface Member {
  userId: number;
  fullName: string;
  email: string;
  role: 'Owner' | 'Participant' | 'Observer';
}

export interface Comment {
  commentId: string;
  userId: number;
  author: string;
  content: string;
  createdAt: string;
  updatedAt: string | null;
}

export type CommentPath = `/${string}/comments`;

@Service()
export class CollaborationApi {
  private readonly api = inject(ApiClient);

  accountId() {
    return this.api
      .get<{ plannerUserId: number | null }>('/test/protected')
      .pipe(map((user) => user.plannerUserId));
  }

  members(tripId: number) {
    const load = (page: number) =>
      this.api.get<{ items: Member[]; page: number; totalPages: number }>(
        `/trips/${tripId}/members?page=${page}&pageSize=100`,
      );
    return load(1).pipe(
      expand(({ page, totalPages }) => (page < totalPages ? load(page + 1) : EMPTY)),
      reduce((members, page) => members.concat(page.items), [] as Member[]),
    );
  }

  addMember(tripId: number, email: string, role: 'Participant' | 'Observer' = 'Participant') {
    return this.api.post<Member>(`/trips/${tripId}/members`, { email, role });
  }

  updateMemberRole(tripId: number, userId: number, role: 'Participant' | 'Observer') {
    return this.api.put<void>(`/trips/${tripId}/members/${userId}`, { role });
  }

  removeMember(tripId: number, userId: number) {
    return this.api.delete(`/trips/${tripId}/members/${userId}`);
  }

  comments(path: CommentPath) {
    return this.api.get<Comment[]>(path);
  }

  addComment(path: CommentPath, content: string) {
    return this.api.post<Comment>(path, { content });
  }

  updateComment(id: string, content: string) {
    return this.api.put<void>(`/comments/${encodeURIComponent(id)}`, { content });
  }

  removeComment(id: string) {
    return this.api.delete(`/comments/${encodeURIComponent(id)}`);
  }
}
