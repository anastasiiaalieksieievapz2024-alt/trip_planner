import { ValidatorFn } from '@angular/forms';

export const tripStatuses = [
  { id: 'planned', label: 'Запланована' },
  { id: 'active', label: 'Активна' },
  { id: 'completed', label: 'Завершена' },
  { id: 'draft', label: 'Чернетка' },
  { id: 'cancelled', label: 'Скасована' },
] as const;

export const transportModes = [
  { id: 'walk', label: 'Пішки', icon: '♟' },
  { id: 'car', label: 'Автомобіль', icon: '▣' },
  { id: 'flight', label: 'Авіапереліт', icon: '✈' },
  { id: 'rail', label: 'Потяг', icon: '▤' },
  { id: 'bus', label: 'Автобус', icon: '▤' },
  { id: 'sea', label: 'Морський транспорт', icon: '⚓' },
  { id: 'metro', label: 'Метро', icon: '▤' },
] as const;

export const eventCategories = [
  { id: 1, name: 'Transport', label: 'Транспорт', icon: '✈', color: 'blue' },
  { id: 2, name: 'Accommodation', label: 'Проживання', icon: '▰', color: 'violet' },
  { id: 3, name: 'Transfer', label: 'Трансфер', icon: '▣', color: 'amber' },
  { id: 4, name: 'Activity', label: 'Активність', icon: '◇', color: 'green' },
  { id: 5, name: 'Meal', label: 'Ресторан', icon: '♨', color: 'rose' },
] as const;

export function eventCategory(type: string) {
  if (type === 'Flight') return eventCategories[0];
  return eventCategories.find(({ name }) => name === type) ?? eventCategories[3];
}

export const bookingStatuses = [
  { id: 'confirmed', label: 'Підтверджено' },
  { id: 'pending', label: 'Очікує підтвердження' },
  { id: 'cancelled', label: 'Скасовано' },
] as const;

export function bookingLabel(status: string) {
  return bookingStatuses.find(({ id }) => id === status.toLowerCase())?.label ?? status;
}

const categoryLabels: Record<string, string> = {
  'City break': 'Міська подорож',
  Beach: 'Відпочинок біля моря',
  Adventure: 'Активний відпочинок',
  Cultural: 'Культурна подорож',
  Family: 'Сімейна подорож',
};

export function tripCategory(category: string) {
  return Object.hasOwn(categoryLabels, category) ? categoryLabels[category] : category;
}

export function tripStatus(status?: string | null) {
  return tripStatuses.find(({ id }) => id === status) ?? tripStatuses[0];
}

export function initials(name: string) {
  return name
    .trim()
    .split(/\s+/)
    .slice(0, 2)
    .map((word) => word[0])
    .join('')
    .toUpperCase();
}

export function travelCover(cover?: string | null) {
  if (cover?.startsWith('/images/') || cover?.startsWith('https://')) return cover;
  return '/images/carpathian-valley.jpg';
}

export function duration(start: string, end: string) {
  const minutes = Math.max(0, Math.round((Date.parse(end) - Date.parse(start)) / 60_000));
  if (!minutes) return '< 1 хв';
  const hours = Math.floor(minutes / 60);
  return [hours && `${hours} год`, minutes % 60 && `${minutes % 60} хв`].filter(Boolean).join(' ');
}

export const nonBlankValue: ValidatorFn = (control) =>
  typeof control.value === 'string' && control.value.trim() ? null : { blank: true };

export async function readAttachment(file: File) {
  if (file.size === 0 || file.size > 5 * 1024 * 1024) {
    throw new Error('Виберіть непорожній файл розміром до 5 МБ.');
  }

  const encoded = await new Promise<string>((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(String(reader.result).split(',')[1]);
    reader.onerror = () => reject(new Error('Не вдалося прочитати файл.'));
    reader.readAsDataURL(file);
  });
  return { fileName: file.name, fileContent: encoded };
}

const previewTypes = {
  pdf: 'application/pdf',
  png: 'image/png',
  jpg: 'image/jpeg',
  jpeg: 'image/jpeg',
  txt: 'text/plain',
};
function previewMime(fileName: string) {
  const extension = fileName.split('.').pop()?.toLowerCase() as keyof typeof previewTypes;
  return Object.hasOwn(previewTypes, extension) ? previewTypes[extension] : undefined;
}

export function canPreview(fileName: string) {
  return !!previewMime(fileName);
}

export function presentFile(blob: Blob, fileName: string, preview = false) {
  const mime = previewMime(fileName);
  const url = URL.createObjectURL(preview && mime ? new Blob([blob], { type: mime }) : blob);
  const link = document.createElement('a');
  link.href = url;
  if (preview && mime) {
    link.target = '_blank';
    link.rel = 'noopener noreferrer';
  } else {
    link.download = fileName;
  }
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
