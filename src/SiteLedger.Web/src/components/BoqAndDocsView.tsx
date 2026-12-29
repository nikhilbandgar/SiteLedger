import { useCallback, useEffect, useState } from 'react';
import { Download, ExternalLink } from 'lucide-react';
import { apiRequest, downloadProtectedFile } from '../api';
import { useAuth } from '../AuthContext';
import { formatBytes, formatMoney, formatQty, shortDateTime, statusBadgeClass } from '../format';
import type { BoqResponse, SiteDocumentItem } from '../types';

export function BoqAndDocsView() {
  const { selectedSiteId, selectedSite } = useAuth();
  const [boq, setBoq] = useState<BoqResponse | null>(null);
  const [docs, setDocs] = useState<SiteDocumentItem[]>([]);
  const [error, setError] = useState<string | null>(null);

  const loadAll = useCallback(async () => {
    if (!selectedSiteId) return;
    setError(null);
    try {
      const [boqData, docList] = await Promise.all([
        apiRequest<BoqResponse>(`/api/sites/${selectedSiteId}/boq`),
        apiRequest<SiteDocumentItem[]>(`/api/sites/${selectedSiteId}/documents?currentDrawingsOnly=false`)
      ]);
      setBoq(boqData);
      setDocs(docList);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load BOQ and documents.');
    }
  }, [selectedSiteId]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  async function openDocument(docId: string) {
    if (!selectedSiteId) return;
    try {
      const res = await apiRequest<{ downloadUrl: string }>(`/api/sites/${selectedSiteId}/documents/${docId}/download-url`);
      window.open(res.downloadUrl, '_blank', 'noopener,noreferrer');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Could not fetch document download URL.');
    }
  }

  return (
    <>
      <div className="page-header">
        <div>
          <h1>BOQ & Site Documents</h1>
          <p>{selectedSite?.name} · Planned quantities, rates & revision-controlled drawings</p>
        </div>
        <button
          type="button"
          className="btn"
          onClick={() =>
            selectedSiteId &&
            void downloadProtectedFile(`/api/sites/${selectedSiteId}/exports/boq.xlsx`, `${selectedSite?.siteCode}_boq.xlsx`)
          }
        >
          <Download size={15} /> Export boq.xlsx
        </button>
      </div>

      {error && <div className="alert alert-error">{error}</div>}

      <div className="card">
        <div className="card-header">
          <h2>Bill of Quantities</h2>
          <strong>Total Planned: {formatMoney(boq?.totalPlannedAmount ?? 0)}</strong>
        </div>
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Code</th>
                <th>Cost Head</th>
                <th>Description</th>
                <th>Unit</th>
                <th className="num">Quantity</th>
                <th className="num">Unit Rate</th>
                <th className="num">Planned Amount</th>
              </tr>
            </thead>
            <tbody>
              {!boq || boq.items.length === 0 ? (
                <tr><td colSpan={7} className="empty-state">No BOQ items defined for this site.</td></tr>
              ) : boq.items.map((item) => (
                <tr key={item.id}>
                  <td className="mono">{item.itemCode}</td>
                  <td>{item.costHead}</td>
                  <td>{item.description}</td>
                  <td>{item.unit}</td>
                  <td className="num">{formatQty(item.quantity)}</td>
                  <td className="num">{formatMoney(item.unitRate)}</td>
                  <td className="num">{formatMoney(item.plannedAmount)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      <div className="card">
        <div className="card-header">
          <h2>Uploaded Site Documents & Drawings ({docs.length})</h2>
        </div>
        <div className="table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>File</th>
                <th>Category</th>
                <th>Drawing / Revision</th>
                <th className="num">Size</th>
                <th>Uploaded</th>
                <th>Open</th>
              </tr>
            </thead>
            <tbody>
              {docs.length === 0 ? (
                <tr><td colSpan={6} className="empty-state">No files uploaded yet. Upload drawings or challans via RustFS presigned URLs in Scalar or API.</td></tr>
              ) : docs.map((d) => (
                <tr key={d.id}>
                  <td>{d.fileName}</td>
                  <td><span className="badge badge-neutral">{d.category}</span></td>
                  <td>
                    {d.drawingCode ? (
                      <>
                        <span className="mono">{d.drawingCode} Rev {d.revisionNumber}</span>{' '}
                        {d.revisionStatus && <span className={statusBadgeClass(d.revisionStatus)}>{d.revisionStatus}</span>}
                      </>
                    ) : '—'}
                  </td>
                  <td className="num">{formatBytes(d.sizeBytes)}</td>
                  <td>{shortDateTime(d.uploadedAtUtc)}</td>
                  <td>
                    <button type="button" className="btn btn-sm" onClick={() => void openDocument(d.id)}>
                      <ExternalLink size={13} /> Open
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </>
  );
}