import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const styles = (path: string) =>
  readFileSync(resolve(process.cwd(), 'frontend/apps/web/src/app', path), 'utf8');

function rule(css: string, selector: string): string {
  const start = css.indexOf(`${selector} {`);
  expect(start, `no rule for ${selector}`).toBeGreaterThan(-1);
  return css.slice(start, css.indexOf('}', start));
}

describe('text on accent surfaces', () => {
  it.each([
    ['start page sign-in button', 'home/home.css', '.hero__cta'],
    ['skip link', 'app.css', '.shell__skip-link'],
  ])('takes the colour that is readable in both themes: %s', (_, path, selector) => {
    expect(rule(styles(path), selector)).toContain('color: var(--roomy-color-on-accent);');
  });
});
