export function parseTripId(value: string | undefined): number | null {
  if (!value || !/^\d+$/.test(value)) {
    return null;
  }

  const id = Number(value);
  return id > 0 && id <= 2_147_483_647 ? id : null;
}
