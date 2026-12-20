import { TestBed } from '@angular/core/testing';

import { ca } from './ca';
import { en } from './en';
import { es } from './es';
import { I18nService, Language, LANGUAGES } from './i18n.service';
import { uk } from './uk';

const DICTIONARIES: Record<Language, Record<string, string>> = { en, uk, es, ca };
const PLURAL_FORMS = ['one', 'few', 'many', 'other'];

/** The distinct {placeholders} of a text. A language may use one twice or once, but never miss or add one. */
function placeholders(text: string): string[] {
  return [...new Set([...text.matchAll(/\{(\w+)\}/g)].map((match) => match[1]))].sort();
}

/** Keys like "list.count.one" belong to the plural family "list.count". */
function pluralFamilies(): string[] {
  const bases = Object.keys(en)
    .filter((key) => PLURAL_FORMS.some((form) => key.endsWith(`.${form}`)))
    .map((key) => key.slice(0, key.lastIndexOf('.')));
  return [...new Set(bases)];
}

describe('translations', () => {
  // Key parity between languages is already enforced by the Messages type at build time. These checks
  // cover what the type cannot: the text inside the keys.
  for (const { code } of LANGUAGES) {
    describe(code, () => {
      const dictionary = DICTIONARIES[code];

      it('has no empty texts', () => {
        const empty = Object.entries(dictionary).filter(([, text]) => !text.trim()).map(([key]) => key);
        expect(empty.join(', ')).toBe('');
      });

      it('uses the same {placeholders} as English in every text', () => {
        const mismatched = Object.keys(en).filter(
          (key) => placeholders(dictionary[key]).join() !== placeholders((en as Record<string, string>)[key]).join()
        );
        expect(mismatched.join(', ')).toBe('');
      });

      it('has all four forms (one, few, many, other) for every plural text', () => {
        const missing = pluralFamilies().flatMap((base) =>
          PLURAL_FORMS.filter((form) => !dictionary[`${base}.${form}`]).map((form) => `${base}.${form}`)
        );
        expect(missing.join(', ')).toBe('');
      });

      it('has no stray whitespace around texts', () => {
        const untrimmed = Object.entries(dictionary).filter(([, text]) => text !== text.trim()).map(([key]) => key);
        expect(untrimmed.join(', ')).toBe('');
      });
    });
  }

  it('names every language in the language list', () => {
    expect(LANGUAGES.map((item) => String(item.code)).sort()).toEqual(Object.keys(DICTIONARIES).sort());
  });
});

describe('I18nService', () => {
  let service: I18nService;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({});
    service = TestBed.inject(I18nService);
  });

  afterEach(() => localStorage.clear());

  describe('t', () => {
    it('translates and fills {placeholders}', () => {
      service.setLanguage('en');
      expect(service.t('error.drone.code.notFound', { code: 'DABCN0021' })).toBe('No drone has the code DABCN0021.');
      service.setLanguage('uk');
      expect(service.t('error.drone.code.notFound', { code: 'DABCN0021' })).toContain('DABCN0021');
    });

    it('leaves an unknown placeholder as it is and returns an unknown key as the key', () => {
      service.setLanguage('en');
      expect(service.t('error.drone.code.notFound', {})).toContain('{code}');
      expect(service.t('no.such.key')).toBe('no.such.key');
    });

    it('remembers the chosen language and sets it on the page', () => {
      service.setLanguage('ca');
      expect(localStorage.getItem('droneaid.language')).toBe('ca');
      expect(document.documentElement.lang).toBe('ca');
    });
  });

  describe('plural', () => {
    it('picks the English forms', () => {
      service.setLanguage('en');
      expect(service.plural('list.count', 1)).toBe('1 drone');
      expect(service.plural('list.count', 0)).toBe('0 drones');
      expect(service.plural('list.count', 5)).toBe('5 drones');
    });

    it('picks the four Ukrainian forms', () => {
      service.setLanguage('uk');
      expect(service.plural('list.count', 1)).toBe('1 дрон');
      expect(service.plural('list.count', 2)).toBe('2 дрони');
      expect(service.plural('list.count', 5)).toBe('5 дронів');
      expect(service.plural('list.count', 21)).toBe('21 дрон');
      expect(service.plural('list.count', 22)).toBe('22 дрони');
      expect(service.plural('list.count', 11)).toBe('11 дронів');
      expect(service.plural('list.count', 1.5)).toBe('1.5 дрона');
    });

    it('returns the key when the family does not exist', () => {
      service.setLanguage('en');
      expect(service.plural('no.such.family', 2)).toBe('no.such.family');
    });
  });

  describe('date', () => {
    const value = '2026-12-16T12:00:00Z';

    it('returns an empty text for no date', () => {
      expect(service.date(null)).toBe('');
      expect(service.date(undefined)).toBe('');
      expect(service.date('')).toBe('');
    });

    it('formats the month name in each language', () => {
      const expected: Record<Language, RegExp> = {
        en: /dec/i,
        uk: /груд/i,
        es: /dic/i,
        ca: /des/i
      };
      for (const { code } of LANGUAGES) {
        service.setLanguage(code);
        const text = service.date(value);
        expect(text).toMatch(expected[code]);
        expect(text).toContain('2026');
      }
    });
  });

  describe('timeAgo', () => {
    const ago = (seconds: number) => new Date(Date.now() - seconds * 1000).toISOString();

    it('returns an empty text for no date', () => {
      expect(service.timeAgo(null)).toBe('');
    });

    it('says "now" for the last minute and counts minutes, hours and days', () => {
      service.setLanguage('en');
      expect(service.timeAgo(ago(10))).toBe('now');
      expect(service.timeAgo(ago(5 * 60))).toBe('5 minutes ago');
      expect(service.timeAgo(ago(3 * 3600))).toBe('3 hours ago');
      expect(service.timeAgo(ago(86400))).toBe('yesterday');
      expect(service.timeAgo(ago(3 * 86400))).toBe('3 days ago');
    });

    it('counts weeks up to two months, then shows the date', () => {
      service.setLanguage('en');
      expect(service.timeAgo(ago(21 * 86400))).toBe('3 weeks ago');
      const old = ago(90 * 86400);
      expect(service.timeAgo(old)).toBe(service.date(old));
    });

    it('uses the language of the page', () => {
      service.setLanguage('es');
      expect(service.timeAgo(ago(86400))).toBe('ayer');
      service.setLanguage('uk');
      expect(service.timeAgo(ago(86400))).toBe('учора');
    });
  });

  describe('error', () => {
    it('translates a known API error code with its arguments', () => {
      service.setLanguage('en');
      const error = { error: { code: 'drone.code.notFound', message: 'x', args: { code: 'DABCN0021' } } };
      expect(service.error(error, 'form.saveFailed')).toBe('No drone has the code DABCN0021.');
    });

    it('uses the message of an unknown code, then the fallback text', () => {
      service.setLanguage('en');
      expect(service.error({ error: { code: 'something.new', message: 'Server text' } }, 'form.saveFailed')).toBe('Server text');
      expect(service.error(null, 'form.saveFailed')).toBe(en['form.saveFailed']);
      expect(service.error({ error: {} }, 'form.saveFailed')).toBe(en['form.saveFailed']);
    });
  });
});
