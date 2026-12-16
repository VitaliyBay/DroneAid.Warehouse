import { buildDroneCode, sanitizeCodeNumber, splitDroneCode } from './drone-code';

describe('drone code prefix', () => {
  it('pads the typed number to four digits after the prefix', () => {
    expect(buildDroneCode('21')).toBe('DABCN0021');
    expect(buildDroneCode('.21')).toBe('DABCN0021');
    expect(buildDroneCode('7')).toBe('DABCN0007');
    expect(buildDroneCode('123')).toBe('DABCN0123');
    expect(buildDroneCode('12345')).toBe('DABCN12345');
  });

  it('returns an empty code when no digits were typed', () => {
    expect(buildDroneCode('')).toBe('');
    expect(buildDroneCode(' .a')).toBe('');
    expect(buildDroneCode(null)).toBe('');
  });

  it('removes non-digits and limits the length', () => {
    expect(sanitizeCodeNumber('DABCN0021')).toBe('0021');
    expect(sanitizeCodeNumber('1234567890')).toBe('123456');
  });

  it('splits a full code and rejects other shapes', () => {
    expect(splitDroneCode('DABCN0021')).toBe('0021');
    expect(splitDroneCode('dabcn0021')).toBe('0021');
    expect(splitDroneCode('NEW1234')).toBeNull();
    expect(splitDroneCode('DABCN')).toBeNull();
    expect(splitDroneCode(null)).toBeNull();
  });
});
