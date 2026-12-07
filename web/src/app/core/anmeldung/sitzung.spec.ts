import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { provideApiConfiguration } from '../api/generiert/api-configuration';
import { TokenDto } from '../api/generiert/models/token-dto';
import { SitzungService } from './sitzung.service';
import { tokenInterceptor } from './token.interceptor';

const ICH = {
  id: 'k1',
  anmeldename: 'anna',
  name: 'Anna',
  email: null,
  istPlattformAdministrator: false,
  geschwindigkeit: null,
  profilbild: null,
  sprache: null,
  passwortWechselNoetig: false,
  zweiFaktorAktiv: false,
  organisationen: [],
};

function token(nummer: number, gueltigMs = 15 * 60_000): TokenDto {
  return {
    zugriffstoken: `zugriff-${nummer}`,
    erneuerungstoken: `erneuerung-${nummer}`,
    sitzungId: 's1',
    zugriffstokenGueltigBis: new Date(Date.now() + gueltigMs).toISOString(),
  };
}

/** Wartet, bis die Promise-Kette die nächste Anfrage abgeschickt hat. */
const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('SitzungService und tokenInterceptor', () => {
  let http: HttpTestingController;
  let sitzung: SitzungService;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
      providers: [
        provideHttpClient(withInterceptors([tokenInterceptor])),
        provideHttpClientTesting(),
        provideApiConfiguration(''),
        provideRouter([{ path: 'anmelden', children: [] }]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    sitzung = TestBed.inject(SitzungService);
  });

  afterEach(() => http.verify());

  async function anmelden(): Promise<void> {
    const ergebnis = sitzung.anmelden('anna', 'geheim');
    const anfrage = http.expectOne('/api/konto/anmelden');
    expect(anfrage.request.headers.has('Authorization')).toBe(false);
    expect(anfrage.request.body.geraeteart).toBe('Browser');
    anfrage.flush({ token: token(1), zweiFaktorVorgang: null });
    await ruhe();
    const ich = http.expectOne('/api/konto/ich');
    expect(ich.request.headers.get('Authorization')).toBe('Bearer zugriff-1');
    ich.flush(ICH);
    expect(await ergebnis).toEqual({ art: 'angemeldet' });
  }

  it('meldet an, speichert das Erneuerungstoken und lädt das Konto', async () => {
    await anmelden();

    expect(localStorage.getItem('sw.erneuerungstoken')).toBe('erneuerung-1');
    expect(sitzung.ich()?.name).toBe('Anna');
  });

  it('verlangt den zweiten Faktor, wenn der Server einen Vorgang meldet', async () => {
    const ergebnis = sitzung.anmelden('anna', 'geheim');
    http.expectOne('/api/konto/anmelden').flush({ token: null, zweiFaktorVorgang: 'v1' });

    expect(await ergebnis).toEqual({ art: 'zweiFaktor', vorgang: 'v1' });
    expect(sitzung.angemeldet()).toBe(false);
  });

  it('erneuert nach «anmeldung.noetig» einmal und wiederholt die Anfrage', async () => {
    await anmelden();
    const antwort = firstValueFrom(TestBed.inject(HttpClient).get('/api/konto/rechte'));
    await ruhe();

    http
      .expectOne('/api/konto/rechte')
      .flush({ code: 'anmeldung.noetig' }, { status: 401, statusText: 'Unauthorized' });
    await ruhe();
    const erneuerung = http.expectOne('/api/konto/erneuern');
    expect(erneuerung.request.body).toEqual({ erneuerungstoken: 'erneuerung-1' });
    erneuerung.flush(token(2));
    await ruhe();
    const wiederholt = http.expectOne('/api/konto/rechte');
    expect(wiederholt.request.headers.get('Authorization')).toBe('Bearer zugriff-2');
    wiederholt.flush([]);

    expect(await antwort).toEqual([]);
    expect(localStorage.getItem('sw.erneuerungstoken')).toBe('erneuerung-2');
  });

  it('beendet die Sitzung, wenn die Erneuerung scheitert', async () => {
    await anmelden();
    const antwort = firstValueFrom(TestBed.inject(HttpClient).get('/api/konto/rechte'));
    await ruhe();

    http
      .expectOne('/api/konto/rechte')
      .flush({ code: 'anmeldung.noetig' }, { status: 401, statusText: 'Unauthorized' });
    await ruhe();
    http
      .expectOne('/api/konto/erneuern')
      .flush({ code: 'sitzung.ungueltig' }, { status: 401, statusText: 'Unauthorized' });

    await expect(antwort).rejects.toBeTruthy();
    expect(sitzung.angemeldet()).toBe(false);
    expect(localStorage.getItem('sw.erneuerungstoken')).toBeNull();
  });

  it('nimmt beim Start die gespeicherte Sitzung wieder auf', async () => {
    localStorage.setItem('sw.erneuerungstoken', 'erneuerung-9');
    const start = sitzung.starten();
    await ruhe();

    http.expectOne('/api/konto/erneuern').flush(token(10));
    await ruhe();
    http.expectOne('/api/konto/ich').flush(ICH);
    await start;

    expect(sitzung.bereit()).toBe(true);
    expect(sitzung.angemeldet()).toBe(true);
  });

  it('erneuert gleichzeitige Anfragen nur einmal', async () => {
    localStorage.setItem('sw.erneuerungstoken', 'erneuerung-9');
    const eins = sitzung.zugriffstoken();
    const zwei = sitzung.zugriffstoken();
    await ruhe();

    http.expectOne('/api/konto/erneuern').flush(token(10));

    expect(await eins).toBe('zugriff-10');
    expect(await zwei).toBe('zugriff-10');
  });
});
