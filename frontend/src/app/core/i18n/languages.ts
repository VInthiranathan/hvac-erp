/**
 * The languages the app ships, in menu order (the default first). Adding one is data, no code:
 *
 * - UI: `public/i18n/<code>.json` with every key `en.json` has, the code here, and its name under
 *   `nav.languages` in every file.
 * - PDF captions: a label set in `PdfLabels` and section text in `PdfTemplateDefaults` on the API,
 *   the code in `PDF_LANGUAGES`, and its name under `pdfTemplates.languages` in every file.
 *
 * `npm run check:i18n` (run by CI) fails until all of that is in place.
 */
export const UI_LANGUAGES = ['en', 'it'] as const;

export type UiLanguage = (typeof UI_LANGUAGES)[number];

/** Languages a PDF template can be printed in; mirrors `PdfLabels.Supported` on the API. */
export const PDF_LANGUAGES = ['en', 'it'] as const;

export type PdfLanguage = (typeof PDF_LANGUAGES)[number];
