export const availableLanguages = [
  { code: 'en', labelKey: 'shell.languageEnglish' },
  { code: 'de', labelKey: 'shell.languageGerman' },
] as const;

export type LanguageCode = (typeof availableLanguages)[number]['code'];

export const defaultLanguage: LanguageCode = 'de';

export function isLanguageCode(candidate: string | null): candidate is LanguageCode {
  return availableLanguages.some((language) => language.code === candidate);
}
