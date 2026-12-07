/**
 * Alarmton im Browser (EI-41), erzeugt mit Web Audio statt Tondateien. Browser spielen Töne erst nach einer
 * Bedienung der Seite; bis dahin bleibt nur die rote Anzeige.
 */
export function alarmtonSpielen(stufe: string, dauerSekunden = 4): void {
  if (stufe === 'Keine' || typeof AudioContext === 'undefined') {
    return;
  }
  const kontext = new AudioContext();
  const lautstaerke = stufe === 'Leise' ? 0.05 : stufe === 'Normal' ? 0.15 : 0.35;
  const intervall = stufe === 'Kritisch' ? 0.25 : 0.5;
  const verstaerker = kontext.createGain();
  verstaerker.connect(kontext.destination);
  for (let zeit = 0; zeit < dauerSekunden; zeit += intervall * 2) {
    const ton = kontext.createOscillator();
    ton.type = 'square';
    ton.frequency.value = (zeit / (intervall * 2)) % 2 === 0 ? 880 : 660;
    ton.connect(verstaerker);
    verstaerker.gain.setValueAtTime(lautstaerke, kontext.currentTime + zeit);
    ton.start(kontext.currentTime + zeit);
    ton.stop(kontext.currentTime + zeit + intervall);
  }
  setTimeout(() => void kontext.close(), (dauerSekunden + 1) * 1000);
}
