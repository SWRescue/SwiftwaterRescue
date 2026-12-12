/** Link für den Direktanruf (EK-10): nur Ziffern und ein führendes «+», sonst null. */
export function telLink(nummer: string | null | undefined): string | null {
  const n = (nummer ?? '').replace(/[^\d+]/g, '').replace(/(?!^)\+/g, '');
  return /\d{3,}/.test(n) ? 'tel:' + n : null;
}
