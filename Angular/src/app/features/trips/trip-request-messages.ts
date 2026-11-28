import { ApiRequestError } from '../../core/http/api-request-error';

export function tripRequestMessages(error: unknown, fallback: string): string[] {
  if (!(error instanceof ApiRequestError)) return [fallback];

  switch (error.kind) {
    case 'network':
      return ['Немає зв’язку з API. Спробуйте ще раз.'];
    case 'unauthorized':
      return ['Сеанс завершився. Увійдіть знову.'];
    case 'forbidden':
      return ['У вас немає прав на цю операцію.'];
    case 'not-found':
      return ['Поїздка відсутня або недоступна.'];
  }

  if ([400, 409, 422].includes(error.response.status)) {
    const body: unknown = error.response.error;
    if (typeof body === 'string' && body.trim()) return [body];
    if (body && typeof body === 'object') {
      if ('errors' in body && body.errors && typeof body.errors === 'object') {
        const messages = Object.values(body.errors)
          .flat()
          .filter((message): message is string => typeof message === 'string' && !!message.trim());
        if (messages.length) return messages;
      }
      if ('message' in body && typeof body.message === 'string' && body.message.trim()) {
        return [body.message];
      }
    }
  }

  return [fallback];
}
