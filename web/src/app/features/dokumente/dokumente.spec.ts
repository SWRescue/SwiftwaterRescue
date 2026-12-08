import { describe, expect, it } from 'vitest';
import { OrdnerDto } from '../../core/api/generiert/models/ordner-dto';
import { baum, groesse, sichererLink } from './dateien';
import { dokumentAdresse, teilbar } from './externe-dokumente';
import { base64, masse } from './fotos';

const zugriff = { alle: true, gruppen: [], rollen: [] };
function ordner(
  id: string,
  elternId: string | null,
  reihenfolge: number,
  name = id,
  t = false,
): OrdnerDto {
  return {
    id,
    elternId,
    reihenfolge,
    name,
    teilbar: t,
    darfVorschlagen: false,
    eingeschraenkt: false,
    eintraege: 0,
    personen: null,
    redigieren: false,
    lesen: zugriff,
    redaktion: zugriff,
    vorschlagen: zugriff,
  };
}

describe('Ordnerbaum', () => {
  it('ordnet nach Reihenfolge und Name mit Tiefe', () => {
    const b = baum([
      ordner('b', null, 1),
      ordner('a', null, 0),
      ordner('a2', 'a', 0),
      ordner('a1', 'a', 0),
    ]);
    expect(b.map((z) => `${z.o.id}:${z.tiefe}`)).toEqual(['a:0', 'a1:1', 'a2:1', 'b:0']);
  });

  it('hängt Ordner ohne sichtbare Eltern oben an, samt Unterordnern', () => {
    const b = baum([ordner('x', 'fehlt', 0), ordner('y', 'x', '0' as unknown as number)]);
    expect(b.map((z) => `${z.o.id}:${z.tiefe}`)).toEqual(['x:0', 'y:1']);
  });

  it('erkennt teilbare Ordner auch über die Eltern', () => {
    const o = [ordner('a', null, 0, 'a', true), ordner('b', 'a', 0), ordner('c', null, 1)];
    expect(teilbar(o, 'b')).toBe(true);
    expect(teilbar(o, 'c')).toBe(false);
    expect(teilbar(o, 'unbekannt')).toBe(false);
  });
});

describe('Hilfen der Ablage', () => {
  it('zeigt Grössen lesbar', () => {
    expect(groesse(512)).toBe('512 B');
    expect(groesse('2048')).toBe('2 kB');
    expect(groesse(5 * 1024 * 1024)).toBe('5.0 MB');
    expect(groesse(null)).toBe('0 B');
  });

  it('lässt nur http(s)-Links zu', () => {
    expect(sichererLink('https://swiss.ch/a')).toBe('https://swiss.ch/a');
    expect(sichererLink('javascript:alert(1)')).toBeNull();
    expect(sichererLink(null)).toBeNull();
  });

  it('baut die Adresse der Gastseite', () => {
    expect(dokumentAdresse('sar', 'a b')).toBe(`${location.origin}/gast/dokumente/sar/a%20b`);
  });
});

describe('Fotos', () => {
  it('verkleinert auf die längste Kante, nie grösser', () => {
    expect(masse(4000, 3000, 2000)).toEqual({ b: 2000, h: 1500 });
    expect(masse(3000, 4000, 2000)).toEqual({ b: 1500, h: 2000 });
    expect(masse(800, 600, 2000)).toEqual({ b: 800, h: 600 });
  });

  it('nimmt Base64 aus einer Data-URL', () => {
    expect(base64('data:image/jpeg;base64,QUJD')).toBe('QUJD');
  });
});
