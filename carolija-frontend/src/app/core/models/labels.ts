import { OrderStatus } from './order.model';

export const LIGHT_LABELS: Record<string, string> = {
  Direct: 'Direktno sunce',
  Indirect: 'Indirektno svjetlo',
  Low: 'Polusjena'
};

export const WATERING_LABELS: Record<string, string> = {
  Low: 'Rijetko zalijevanje',
  Moderate: 'Umjereno zalijevanje',
  High: 'Često zalijevanje'
};

export const ORDER_STATUS_LABELS: Record<OrderStatus, string> = {
  Pending: 'Na čekanju',
  Approved: 'Potvrđena',
  Shipped: 'Poslana',
  Delivered: 'Isporučena',
  Canceled: 'Otkazana'
};

export const ORDER_STATUSES: OrderStatus[] = ['Pending', 'Approved', 'Shipped', 'Delivered', 'Canceled'];

export function mainImageOf(images?: { imageUrl: string; isMain: boolean }[] | null): string {
  if (!images || images.length === 0) return '';
  return (images.find(i => i.isMain) ?? images[0]).imageUrl ?? '';
}

export function errorMessage(err: any, fallback: string): string {
  const body = err?.error;
  if (body?.message) return body.message;
  if (body?.errors) {
    const messages = Object.values(body.errors as Record<string, string[]>).flat();
    if (messages.length) return messages.join(' ');
  }
  if (err?.status === 0) return 'Server nije dostupan. Provjerite internet vezu i pokušajte ponovo.';
  if (err?.status === 429) return 'Previše pokušaja. Pokušajte ponovo za nekoliko minuta.';
  return fallback;
}
