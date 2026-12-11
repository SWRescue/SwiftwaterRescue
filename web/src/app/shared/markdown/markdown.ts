/**
 * Kleiner Markdown-Umsetzer für die Bedienungsanleitung (BA-02): Überschriften mit Anker `{#anker}`, Absätze,
 * Listen, Tabellen, Zitate als Hinweis, fett, kursiv, Code, Links und Bilder. Alles wird zuerst maskiert;
 * Links nur relativ, als Anker oder https, Bilder nur relativ (aus dem Ordner der Anleitung).
 */
export function markdownZuHtml(text: string, bildpfad = ''): string {
  const zeilen = text.replace(/\r\n?/g, '\n').split('\n');
  const aus: string[] = [];
  let i = 0;
  while (i < zeilen.length) {
    const zeile = zeilen[i];
    if (!zeile.trim()) {
      i++;
      continue;
    }
    const titel = /^(#{1,4})\s+(.*?)(?:\s+\{#([a-z0-9_-]+)\})?\s*$/i.exec(zeile);
    if (titel) {
      const stufe = titel[1].length;
      const anker = titel[3] ?? ankerAus(titel[2]);
      aus.push(`<h${stufe} id="${anker}">${inline(titel[2], bildpfad)}</h${stufe}>`);
      i++;
      continue;
    }
    if (/^\s*[-*]\s+/.test(zeile) || /^\s*\d+\.\s+/.test(zeile)) {
      const geordnet = /^\s*\d+\./.test(zeile);
      const muster = geordnet ? /^\s*\d+\.\s+/ : /^\s*[-*]\s+/;
      const punkte: string[] = [];
      while (i < zeilen.length && muster.test(zeilen[i])) {
        let punkt = zeilen[i].replace(muster, '');
        i++;
        while (i < zeilen.length && /^\s{2,}\S/.test(zeilen[i]) && !muster.test(zeilen[i])) {
          punkt += ' ' + zeilen[i].trim();
          i++;
        }
        punkte.push(`<li>${inline(punkt, bildpfad)}</li>`);
      }
      const tag = geordnet ? 'ol' : 'ul';
      aus.push(`<${tag}>${punkte.join('')}</${tag}>`);
      continue;
    }
    if (zeile.startsWith('|')) {
      const tabelle: string[][] = [];
      while (i < zeilen.length && zeilen[i].startsWith('|')) {
        const zellen = zeilen[i]
          .trim()
          .replace(/^\||\|$/g, '')
          .split('|')
          .map((z) => z.trim());
        if (!zellen.every((z) => /^:?-{3,}:?$/.test(z))) {
          tabelle.push(zellen);
        }
        i++;
      }
      const [kopf, ...rest] = tabelle;
      const th = kopf.map((z) => `<th>${inline(z, bildpfad)}</th>`).join('');
      const td = rest
        .map((r) => `<tr>${r.map((z) => `<td>${inline(z, bildpfad)}</td>`).join('')}</tr>`)
        .join('');
      aus.push(`<table><thead><tr>${th}</tr></thead><tbody>${td}</tbody></table>`);
      continue;
    }
    if (zeile.startsWith('>')) {
      const teile: string[] = [];
      while (i < zeilen.length && zeilen[i].startsWith('>')) {
        teile.push(zeilen[i].replace(/^>\s?/, ''));
        i++;
      }
      aus.push(`<aside class="hinweisbox">${inline(teile.join(' '), bildpfad)}</aside>`);
      continue;
    }
    const absatz: string[] = [];
    while (
      i < zeilen.length &&
      zeilen[i].trim() &&
      !/^(#{1,4}\s|\s*[-*]\s|\s*\d+\.\s|\||>)/.test(zeilen[i])
    ) {
      absatz.push(zeilen[i].trim());
      i++;
    }
    aus.push(`<p>${inline(absatz.join(' '), bildpfad)}</p>`);
  }
  return aus.join('\n');
}

/** Anker aus einem Titel: klein, Umlaute ausgeschrieben, sonst nur Buchstaben, Ziffern und Bindestriche. */
export function ankerAus(titel: string): string {
  return titel
    .toLowerCase()
    .replace(/ä/g, 'ae')
    .replace(/ö/g, 'oe')
    .replace(/ü/g, 'ue')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-|-$/g, '');
}

function maskieren(text: string): string {
  return text
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
}

function linkErlaubt(ziel: string): boolean {
  return (
    /^https:\/\//i.test(ziel) ||
    /^#[a-z0-9_-]+$/i.test(ziel) ||
    /^[a-z0-9_-]+(#[a-z0-9_-]+)?$/i.test(ziel)
  );
}

function inline(text: string, bildpfad: string): string {
  const codes: string[] = [];
  let s = text.replace(/`([^`]+)`/g, (_, c: string) => {
    codes.push(`<code>${maskieren(c)}</code>`);
    return `\uE000${codes.length - 1}\uE000`;
  });
  s = maskieren(s);
  s = s.replace(
    /!\[([^\]]*)\]\(([a-z0-9_./-]+\.(?:png|jpg|webp|svg))\)/gi,
    (_, alt: string, pfad: string) =>
      pfad.includes('..') ? '' : `<img src="${bildpfad}${pfad}" alt="${alt}" loading="lazy">`,
  );
  s = s.replace(/\[([^\]]+)\]\(([^)\s]+)\)/g, (ganz, inhalt: string, ziel: string) => {
    const roh = ziel.replace(/&amp;/g, '&');
    if (!linkErlaubt(roh)) {
      return inhalt;
    }
    const extern = roh.startsWith('https:');
    return `<a href="${ziel}"${extern ? ' target="_blank" rel="noopener"' : ''}>${inhalt}</a>`;
  });
  s = s.replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');
  s = s.replace(/(^|[^*])\*([^*\s][^*]*)\*/g, '$1<em>$2</em>');
  return s.replace(/\uE000(\d+)\uE000/g, (_, n: string) => codes[Number(n)]);
}
