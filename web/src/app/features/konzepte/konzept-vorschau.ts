import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import * as L from 'leaflet';
import { LageeinstellungenDto } from '../../core/api/generiert/models/lageeinstellungen-dto';
import { korridor, LL } from '../lage/geo';
import { esc, farbeOk, grundkarte } from '../lage/grundkarte';
import { Konzeptentwurf, punkteLesen } from './konzepte';

/** Vorschaukarte des Konzeptformulars: zeigt Geltungsbereich und Elemente, meldet Klicks für neue Punkte. */
@Component({
  selector: 'sw-konzept-vorschau',
  template: `<div #karte class="karte" data-test="konzept-karte"></div>`,
  styles: `
    .karte {
      height: 24rem;
      border-radius: 0.5rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KonzeptVorschau {
  readonly einstellungen = input<LageeinstellungenDto | undefined>();
  readonly klick = output<LL>();
  private readonly element = viewChild.required<ElementRef<HTMLElement>>('karte');
  private readonly karte = signal<L.Map | null>(null);
  private readonly ebene = L.featureGroup();
  private grund: L.Layer | null = null;
  private zuletzt: Konzeptentwurf | null = null;

  constructor() {
    afterNextRender(() => {
      const m = L.map(this.element().nativeElement).setView([46.8, 8.2], 8);
      L.control.scale({ imperial: false }).addTo(m);
      this.ebene.addTo(m);
      m.on('click', (e: L.LeafletMouseEvent) =>
        this.klick.emit({ lat: +e.latlng.lat.toFixed(6), lon: +e.latlng.lng.toFixed(6) }),
      );
      this.karte.set(m);
      if (this.zuletzt) {
        this.zeichnen(this.zuletzt, true);
      }
    });
    effect(() => {
      const m = this.karte();
      const e = this.einstellungen();
      if (!m || !e?.karten.length || this.grund) {
        return;
      }
      const k = e.karten.find((x) => x.schluessel === e.standardKarte) ?? e.karten[0];
      this.grund = grundkarte(k).addTo(m);
    });
    inject(DestroyRef).onDestroy(() => this.karte()?.remove());
  }

  /** Zeichnet den Entwurf neu; einpassen = Ausschnitt auf den Inhalt setzen. */
  zeichnen(f: Konzeptentwurf, einpassen = false): void {
    this.zuletzt = f;
    const m = this.karte();
    if (!m) {
      return;
    }
    this.ebene.clearLayers();
    const ll = (p: number[]) => L.latLng(p[0], p[1]);
    const gebiet = { color: '#2563eb', weight: 2, dashArray: '6 6', fillOpacity: 0.08 };
    if (f.geltung === 'bereich') {
      const b = punkteLesen(f.bereich) ?? [];
      if (b.length >= 3) {
        L.polygon(b.map(ll), gebiet).addTo(this.ebene);
      } else {
        b.forEach((p) => L.circleMarker(ll(p), { radius: 4, color: '#2563eb' }).addTo(this.ebene));
      }
    } else {
      for (const l of f.linien) {
        if (l.length > 1) {
          const pts = l.map((p) => ({ lat: p[0], lon: p[1] }));
          L.polygon(
            korridor(pts, f.puffer).map((p) => L.latLng(p.lat, p.lon)),
            gebiet,
          ).addTo(this.ebene);
          L.polyline(l.map(ll), { color: '#2563eb', weight: 3 }).addTo(this.ebene);
        }
      }
      for (const [k, text] of [
        ['A', f.a],
        ['B', f.b],
      ]) {
        const p = punkteLesen(text)?.[0];
        if (p) {
          L.marker(ll(p), {
            icon: L.divIcon({ className: 'konzept-ab', html: k, iconSize: [22, 22] }),
          }).addTo(this.ebene);
        }
      }
    }
    for (const e of f.elemente) {
      const p = punkteLesen(e.punkte) ?? [];
      const farbe = farbeOk(e.farbe, '#ff4d2e');
      const titel = esc(e.name || e.art);
      if (e.art === 'bereich' && p.length >= 3) {
        L.polygon(p.map(ll), { color: farbe, weight: 2, fillOpacity: 0.15 })
          .bindTooltip(titel)
          .addTo(this.ebene);
      } else if (e.art === 'linie' && p.length >= 2) {
        L.polyline(p.map(ll), { color: farbe, weight: 3 }).bindTooltip(titel).addTo(this.ebene);
      } else {
        p.forEach((q) =>
          L.circleMarker(ll(q), { radius: 7, color: farbe, fillOpacity: 0.7 })
            .bindTooltip(titel)
            .addTo(this.ebene),
        );
      }
    }
    const grenzen = this.ebene.getBounds();
    if (einpassen && grenzen.isValid()) {
      m.fitBounds(grenzen, { padding: [20, 20], maxZoom: 16 });
    }
  }
}
