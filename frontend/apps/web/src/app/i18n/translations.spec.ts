import germanTexts from '../../../public/i18n/de.json';
import englishTexts from '../../../public/i18n/en.json';

function keysOf(texts: object, parent = ''): string[] {
  return Object.entries(texts).flatMap(([name, value]) =>
    typeof value === 'string' ? `${parent}${name}` : keysOf(value, `${parent}${name}.`),
  );
}

describe('Translations', () => {
  it('has the same keys in German and English', () => {
    expect(keysOf(englishTexts).sort()).toEqual(keysOf(germanTexts).sort());
  });
});
