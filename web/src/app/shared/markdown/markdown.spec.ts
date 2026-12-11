import { markdownZuHtml } from './markdown';

describe('markdownZuHtml', () => {
  it('setzt Überschriften mit Anker, Listen, Tabellen und Hervorhebungen um', () => {
    const html = markdownZuHtml(
      '## Einsatz starten {#start}\n\n- **fett** und *kursiv*\n- `code`\n\n| A | B |\n|---|---|\n| 1 | 2 |',
    );
    expect(html).toContain('<h2 id="start">Einsatz starten</h2>');
    expect(html).toContain('<li><strong>fett</strong> und <em>kursiv</em></li>');
    expect(html).toContain('<code>code</code>');
    expect(html).toContain('<td>2</td>');
  });

  it('maskiert HTML und lässt nur sichere Links und Bilder zu', () => {
    const html = markdownZuHtml(
      '<script>x</script> [a](javascript:alert(1)) [b](karte#ebenen) ![c](img/k.png) ![d](../x.png)',
      'hilfe/',
    );
    expect(html).not.toContain('<script>');
    expect(html).not.toContain('javascript:');
    expect(html).toContain('<a href="karte#ebenen">b</a>');
    expect(html).toContain('<img src="hilfe/img/k.png" alt="c" loading="lazy">');
    expect(html).not.toContain('../x.png');
  });
});
