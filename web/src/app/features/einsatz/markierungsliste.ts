/** Gliederung des Fensters «Markierungen» (MB-02, MB-18). */
export interface Standortlike {
  id: string;
  name: string;
  kategorieId: string | null;
  aktiv: boolean;
}
export interface Kategorielike {
  id: string;
  name: string;
  sortierung: number | string;
  priorisiert?: boolean;
}
export interface Kategoriegruppe<T> {
  /** Kennung der Kategorie; '' = ohne Kategorie. */
  id: string;
  name: string;
  standorte: T[];
}
export type AbschnittArt = 'prio' | 'im' | 'aus' | 'alle';
export interface Standortabschnitt<T> {
  art: AbschnittArt;
  gruppen: Kategoriegruppe<T>[];
}

function gruppieren<T extends Standortlike>(
  standorte: T[],
  kategorien: Kategorielike[],
  ohne: string,
): Kategoriegruppe<T>[] {
  const sortiert = [...kategorien].sort((a, b) => Number(a.sortierung) - Number(b.sortierung));
  const bekannt = new Set(kategorien.map((k) => k.id));
  const aus = sortiert
    .map((k) => ({
      id: k.id,
      name: k.name,
      standorte: standorte.filter((s) => s.kategorieId === k.id),
    }))
    .filter((g) => g.standorte.length);
  const rest = standorte.filter((s) => !s.kategorieId || !bekannt.has(s.kategorieId));
  if (rest.length) {
    aus.push({ id: '', name: ohne, standorte: rest });
  }
  return aus;
}

/**
 * Feste Standorte in Abschnitte: priorisierte Kategorien immer zuoberst (die im Einsatzgebiet zuerst),
 * dann «Im Einsatzgebiet» und «Ausserhalb». Ohne Suchgebiet (abstand = null) ein einziger Abschnitt.
 * nahe = Distanz in Metern, bis zu der ein Standort als im Einsatzgebiet gilt (0 = nur im Suchgebiet).
 */
export function standortAbschnitte<T extends Standortlike>(
  standorte: T[],
  kategorien: Kategorielike[],
  abstand: ((s: T) => number) | null,
  nahe: number,
  ohne: string,
): Standortabschnitt<T>[] {
  const aktive = standorte.filter((s) => s.aktiv);
  const prio = new Set(kategorien.filter((k) => k.priorisiert).map((k) => k.id));
  const istPrio = (s: T) => !!s.kategorieId && prio.has(s.kategorieId);
  if (!abstand) {
    const p = aktive.filter(istPrio);
    return [
      { art: 'prio' as const, gruppen: gruppieren(p, kategorien, ohne) },
      {
        art: 'alle' as const,
        gruppen: gruppieren(
          aktive.filter((s) => !istPrio(s)),
          kategorien,
          ohne,
        ),
      },
    ].filter((a) => a.gruppen.length);
  }
  const d = new Map(aktive.map((s) => [s.id, abstand(s)]));
  const im = (s: T) => (d.get(s.id) ?? Infinity) <= nahe;
  const p = aktive
    .filter(istPrio)
    .sort((a, b) => Number(im(b)) - Number(im(a)) || d.get(a.id)! - d.get(b.id)!);
  const nachNaehe = (l: T[]) => [...l].sort((a, b) => d.get(a.id)! - d.get(b.id)!);
  return [
    { art: 'prio' as const, gruppen: gruppieren(p, kategorien, ohne) },
    {
      art: 'im' as const,
      gruppen: gruppieren(nachNaehe(aktive.filter((s) => !istPrio(s) && im(s))), kategorien, ohne),
    },
    {
      art: 'aus' as const,
      gruppen: gruppieren(
        aktive.filter((s) => !istPrio(s) && !im(s)),
        kategorien,
        ohne,
      ),
    },
  ].filter((a) => a.gruppen.length);
}

/** Auf dem Gerät gemerkte, zugeklappte Gruppen (MB-02); «Ausserhalb» ist anfangs zu. */
const ZU = 'sw_markierungen_zu';
export function zugeklappt(): Set<string> {
  try {
    const v = localStorage.getItem(ZU);
    return new Set(v ? (JSON.parse(v) as string[]) : ['aus']);
  } catch {
    return new Set(['aus']);
  }
}
export function zuklappenMerken(zu: Set<string>): void {
  try {
    localStorage.setItem(ZU, JSON.stringify([...zu]));
  } catch {
    // privater Modus
  }
}
