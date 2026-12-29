export function formatMoney(amount: number, currency = 'INR'): string {
  try {
    return new Intl.NumberFormat('en-IN', {
      style: 'currency',
      currency,
      maximumFractionDigits: 2
    }).format(amount);
  } catch {
    return `${currency} ${amount.toLocaleString('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
  }
}

export function formatQty(value: number): string {
  return value.toLocaleString('en-IN', { maximumFractionDigits: 3 });
}

export function todayIso(): string {
  return new Date().toISOString().slice(0, 10);
}

export function shortDateTime(iso: string | null | undefined): string {
  if (!iso) return '—';
  return new Date(iso).toLocaleString('en-IN', {
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit'
  });
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

export function statusBadgeClass(status: string): string {
  const s = status.toLowerCase();
  if (['approved', 'verified', 'paid', 'received', 'active', 'completed', 'current', 'convertedtopo'].includes(s)) {
    return 'badge badge-ok';
  }
  if (['submitted', 'pendingapproval', 'partiallypaid', 'partiallyreceived', 'assigned', 'dispatched', 'issued', 'rectified'].includes(s)) {
    return 'badge badge-warn';
  }
  if (['rejected', 'critical', 'high', 'reopened', 'terminated', 'cancelled', 'voided', 'low stock'].includes(s)) {
    return 'badge badge-bad';
  }
  if (['open', 'planning', 'draft'].includes(s)) {
    return 'badge badge-info';
  }
  return 'badge badge-neutral';
}

export function makeRef(prefix: string): string {
  const stamp = Date.now().toString(36).slice(-5).toUpperCase();
  return `${prefix}-${stamp}`;
}

export function makeIdempotencyKey(): string {
  return typeof crypto.randomUUID === 'function'
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(36).slice(2)}`;
}