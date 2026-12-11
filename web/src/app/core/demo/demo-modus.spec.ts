import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { beforeEach, describe, expect, it } from 'vitest';
import { DemoModus, demoInterceptor, demoPfad } from './demo-modus';

describe('demoInterceptor', () => {
  let http: HttpClient;
  let kontrolle: HttpTestingController;
  let demo: DemoModus;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([demoInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    kontrolle = TestBed.inject(HttpTestingController);
    demo = TestBed.inject(DemoModus);
  });

  it('beantwortet Anfragen der Demo-Organisation im Browser', async () => {
    demo.bearbeiter = (m, p) => ({ status: 200, body: { m, p } });
    const antwort = await firstValueFrom(http.get('/api/t/_demo/einsaetze?x=1'));
    expect(antwort).toEqual({ m: 'GET', p: '/api/t/_demo/einsaetze?x=1' });
    kontrolle.verify();
  });

  it('meldet Unbekanntes als «demo.nicht_verfuegbar»', async () => {
    demo.bearbeiter = () => null;
    await expect(firstValueFrom(http.get('/api/t/_demo/funk'))).rejects.toMatchObject({
      status: 404,
      error: { code: 'demo.nicht_verfuegbar' },
    });
  });

  it('lässt echte Organisationen durch und allgemeine Routen nur ohne Demo', async () => {
    demo.bearbeiter = () => ({ status: 200, body: [] });
    void firstValueFrom(http.get('/api/t/wr/einsaetze'));
    void firstValueFrom(http.get('/api/geodaten/gewaessernetz'));
    kontrolle.expectOne('/api/t/wr/einsaetze');
    kontrolle.expectOne('/api/geodaten/gewaessernetz');
    demo.aktiv.set(true);
    const netz = await firstValueFrom(http.get('/api/geodaten/gewaessernetz'));
    expect(netz).toEqual([]);
    demo.ueberServer.set(true);
    void firstValueFrom(http.get('/api/geodaten/gewaessernetz'));
    kontrolle.expectOne('/api/geodaten/gewaessernetz');
    kontrolle.verify();
  });

  it('liest den Pfad ohne Basisadresse', () => {
    expect(demoPfad('https://a.ch/api/t/_demo/x?y=1')).toBe('/api/t/_demo/x?y=1');
  });
});
