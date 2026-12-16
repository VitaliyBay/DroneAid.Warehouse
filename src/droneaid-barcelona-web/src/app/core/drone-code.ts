/** Every drone label starts with this prefix; users only type the number that follows it. */
export const DRONE_CODE_PREFIX = 'DABCN';

const MIN_DIGITS = 4;
const MAX_DIGITS = 6;

/** Keeps only the digits of what the user typed (so ".21" or "DABCN0021" both work) and limits the length. */
export function sanitizeCodeNumber(raw: string | null | undefined): string {
  return (raw ?? '').replace(/\D/g, '').slice(0, MAX_DIGITS);
}

/** Builds the full drone code from the typed number: "21" becomes "DABCN0021". Empty when nothing was typed. */
export function buildDroneCode(raw: string | null | undefined): string {
  const digits = sanitizeCodeNumber(raw);
  return digits ? DRONE_CODE_PREFIX + digits.padStart(MIN_DIGITS, '0') : '';
}

/** The number part of a full code ("DABCN0021" gives "0021"), or null when the code has another shape. */
export function splitDroneCode(code: string | null | undefined): string | null {
  const match = new RegExp(`^${DRONE_CODE_PREFIX}([0-9]{1,${MAX_DIGITS}})$`, 'i').exec((code ?? '').trim());
  return match ? match[1] : null;
}
