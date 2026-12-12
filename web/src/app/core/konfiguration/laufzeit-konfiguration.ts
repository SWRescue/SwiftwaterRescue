/** Einstellungen, die je Umgebung verschieden sind; liegen in `config.json` neben `index.html`. */
export interface LaufzeitKonfiguration {
  /** Basisadresse der API ohne `/` am Ende; leer = gleiche Adresse wie die Oberfläche (IIS). */
  apiBasis: string;
  /** System für App-Symbole und Name der installierten App (RB-11): `prod` ohne Rand, `test` orange, `dev` grün. */
  system: 'prod' | 'test' | 'dev';
}

const STANDARD: LaufzeitKonfiguration = { apiBasis: '', system: 'dev' };

export async function ladeLaufzeitKonfiguration(
  holen: typeof fetch = fetch,
): Promise<LaufzeitKonfiguration> {
  try {
    const antwort = await holen('config.json', { cache: 'no-cache' });
    if (!antwort.ok) {
      return STANDARD;
    }
    const daten = (await antwort.json()) as Partial<LaufzeitKonfiguration>;
    const system = daten.system === 'prod' || daten.system === 'test' ? daten.system : 'dev';
    return { apiBasis: (daten.apiBasis ?? '').replace(/\/+$/, ''), system };
  } catch {
    return STANDARD;
  }
}
