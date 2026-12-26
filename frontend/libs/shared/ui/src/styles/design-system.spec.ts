import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

type Theme = 'light' | 'dark';
type Colour = readonly number[];

const sourceFolder = resolve(import.meta.dirname, '..');
const stylesheet = (path: string) => readFileSync(resolve(sourceFolder, path), 'utf8');

const designSystem = stylesheet('styles/design-system.css');

const white: Colour = [255, 255, 255];

function rule(css: string, selector: string): string {
  const start = css.indexOf(`${selector} {`);
  expect(start, `no rule for ${selector}`).toBeGreaterThan(-1);
  return css.slice(start, css.indexOf('}', start));
}

function declaration(css: string, selector: string, property: string): string {
  const value = new RegExp(`[\\s;]${property}:([^;]+);`).exec(rule(css, selector))?.[1];
  expect(value, `${selector} declares no ${property}`).toBeDefined();
  return value ?? '';
}

function inTheme(value: string, theme: Theme): string {
  return value
    .replace(/var\((--[\w-]+)\)/g, (_, token: string) => declaration(designSystem, ':root', token))
    .replace(/light-dark\(\s*(#\w{6}),\s*(#\w{6})\s*\)/g, theme === 'light' ? '$1' : '$2');
}

function colours(value: string): Colour[] {
  return (value.match(/#[\da-f]{6}/gi) ?? []).map((hex) =>
    [1, 3, 5].map((start) => parseInt(hex.slice(start, start + 2), 16)),
  );
}

function blend(top: Colour, bottom: Colour, share: number): Colour {
  return top.map((channel, index) => channel * share + bottom[index] * (1 - share));
}

function luminance(colour: Colour): number {
  const [red, green, blue] = colour
    .map((channel) => channel / 255)
    .map((channel) => (channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4));
  return 0.2126 * red + 0.7152 * green + 0.0722 * blue;
}

function contrast(first: Colour, second: Colour): number {
  const [darker, lighter] = [luminance(first), luminance(second)].sort((a, b) => a - b);
  return (lighter + 0.05) / (darker + 0.05);
}

function pointsAlong(stops: Colour[]): Colour[] {
  return stops
    .slice(1)
    .flatMap((stop, index) =>
      Array.from({ length: 51 }, (_, step) => blend(stop, stops[index], step / 50)),
    );
}

function lowestContrast(
  stops: Colour[],
  text: (background: Colour) => Colour,
  background: (point: Colour) => Colour = (point) => point,
): number {
  expect(stops.length).toBeGreaterThan(1);
  return Math.min(
    ...pointsAlong(stops).map((point) => contrast(text(background(point)), background(point))),
  );
}

describe.each<Theme>(['light', 'dark'])('text on the brand gradients in the %s theme', (theme) => {
  it.each([
    ['avatar initials', stylesheet('lib/avatar/avatar.css'), '.avatar'],
    ['hovered accent button', designSystem, '.roomy-button--accent:hover'],
    ['sidebar text', stylesheet('lib/layout/layout.css'), '.layout__sidebar'],
  ])('keeps the %s readable at every point', (_, css, selector) => {
    const gradient = colours(inTheme(declaration(css, selector, 'background'), theme));
    const [text] = colours(inTheme(declaration(css, selector, 'color'), theme));

    expect(lowestContrast(gradient, () => text)).toBeGreaterThanOrEqual(4.5);
  });

  it('keeps translucent and highlighted sidebar links readable', () => {
    const gradient = colours(inTheme('var(--roomy-gradient-sidebar)', theme));

    expect(
      lowestContrast(gradient, (background) => blend(white, background, 0.85)),
    ).toBeGreaterThanOrEqual(4.5);
    expect(
      lowestContrast(
        gradient,
        () => white,
        (point) => blend(white, point, 0.22),
      ),
    ).toBeGreaterThanOrEqual(4.5);
  });
});

describe('reduced motion', () => {
  const reducedMotion = designSystem.slice(
    designSystem.indexOf('@media (prefers-reduced-motion: reduce)'),
  );

  it('stops every transition and animation, also those of component styles', () => {
    const everything = rule(reducedMotion, '*,\n  *::before,\n  *::after');

    expect(everything).toContain('transition: none !important');
    expect(everything).toContain('animation: none !important');
  });

  it('keeps hovered buttons and cards in place', () => {
    expect(
      declaration(
        reducedMotion,
        '.roomy-button--accent:hover,\n  .roomy-card--interactive:hover',
        'transform',
      ).trim(),
    ).toBe('none');
  });
});
