/** Einstellungen, die je Umgebung verschieden sind; liegen in `config.json` neben `index.html`. */
export interface LaufzeitKonfiguration {
  /** Basisadresse der API ohne `/` am Ende; leer = gleiche Adresse wie die Oberfläche (IIS). */
  apiBasis: string;
}

const STANDARD: LaufzeitKonfiguration = { apiBasis: '' };

export async function ladeLaufzeitKonfiguration(
  holen: typeof fetch = fetch,
): Promise<LaufzeitKonfiguration> {
  try {
    const antwort = await holen('config.json', { cache: 'no-cache' });
    if (!antwort.ok) {
      return STANDARD;
    }
    const daten = (await antwort.json()) as Partial<LaufzeitKonfiguration>;
    return { apiBasis: (daten.apiBasis ?? '').replace(/\/+$/, '') };
  } catch {
    return STANDARD;
  }
}
