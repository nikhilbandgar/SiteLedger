export function normalizeWhatsAppNumber(raw: string): string {
  const digits = raw.replace(/\D/g, '');
  if (!digits) return '';
  // 10-digit Indian mobile -> prefix 91
  if (digits.length === 10) return `91${digits}`;
  // Leading 0 on 11-digit Indian number (e.g. 09876543210)
  if (digits.length === 11 && digits.startsWith('0')) return `91${digits.slice(1)}`;
  return digits;
}

function downloadBlob(blob: Blob, filename: string): void {
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 10_000);
}

export async function shareMessageAndPdf(opts: {
  phone?: string;
  title: string;
  text: string;
  pdfBlob?: Blob;
  pdfFilename?: string;
}): Promise<'native' | 'wa-web'> {
  const { phone = '', title, text, pdfBlob, pdfFilename = 'document.pdf' } = opts;

  // Use the native/OS share sheet first so the PDF attaches directly when supported.
  // Because Web Share API cannot pass a phone number, WhatsApp will ask whom to share with.
  if (
    pdfBlob &&
    typeof navigator !== 'undefined' &&
    'share' in navigator &&
    'canShare' in navigator
  ) {
    const file = new File([pdfBlob], pdfFilename, { type: 'application/pdf' });
    if (navigator.canShare({ files: [file] })) {
      try {
        await navigator.share({ title, text, files: [file] });
        return 'native';
      } catch {
        // User cancelled or browser blocked; fall through to download + wa.me
      }
    }
  }

  if (pdfBlob) {
    downloadBlob(pdfBlob, pdfFilename);
  }

  const normalized = normalizeWhatsAppNumber(phone);
  const base = normalized ? `https://wa.me/${normalized}` : 'https://wa.me/';
  window.open(`${base}?text=${encodeURIComponent(text)}`, '_blank', 'noopener,noreferrer');
  return 'wa-web';
}

export function formatWhatsAppBillMessage(parts: {
  companyName: string;
  siteLabel: string;
  docTitle: string;
  docNumber: string;
  partyLabel: string;
  partyName: string;
  amount: string;
  status: string;
  date: string;
  extraLines?: string[];
}): string {
  const lines = [
    `*${parts.docTitle}*`,
    `${parts.companyName} | ${parts.siteLabel}`,
    `Ref: *${parts.docNumber}*`,
    `${parts.partyLabel}: ${parts.partyName}`,
    `Amount: *${parts.amount}*`,
    `Status: ${parts.status}`,
    `Date: ${parts.date}`,
    ...(parts.extraLines ?? []),
    '',
    'PDF copy downloaded / attached for your records.'
  ];
  return lines.join('\n');
}