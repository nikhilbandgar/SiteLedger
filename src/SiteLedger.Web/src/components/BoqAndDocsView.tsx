import { useCallback, useEffect, useRef, useState, type ChangeEvent, type FormEvent } from 'react';
import { Download, ExternalLink, Upload, X } from 'lucide-react';
// import { apiRequest, downloadProtectedFile } from '../api';
import { useAuth } from '../AuthContext';
import { formatBytes, formatMoney, formatQty, shortDateTime, statusBadgeClass } from '../format';
import type { BoqResponse, SiteDocumentItem } from '../types';
import { apiRequest, downloadProtectedFile, openProtectedFile } from '../api';

// Verify numeric values for categories 2-5 against DocumentCategory in SiteLedger.Api/Domain/Enums.cs
const DOCUMENT_CATEGORIES = [
  { value: 1, label: 'Drawing', isDrawing: true },
  { value: 2, label: 'Challan / GRN', isDrawing: false },
  { value: 3, label: 'Site Photo', isDrawing: false },
  { value: 4, label: 'Invoice / Bill', isDrawing: false },
  { value: 5, label: 'Other', isDrawing: false }
] as const;

interface UploadedDocumentResponse {
  id: string;
  fileName: string;
  uploadStatus: string;
  sizeBytes: number;
  drawingCode: string | null;
  revisionNumber: number | null;
  revisionStatus: string | null;
}

export function BoqAndDocsView() {
  const { session, selectedSiteId, selectedSite } = useAuth();
  const canUpload = session?.user.role !== 'ClientViewer';

  const [boq, setBoq] = useState<BoqResponse | null>(null);
  const [docs, setDocs] = useState<SiteDocumentItem[]>([]);
  const [currentDrawingsOnly, setCurrentDrawingsOnly] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Upload modal state
  const [showUpload, setShowUpload] = useState(false);
  const [file, setFile] = useState<File | null>(null);
  const [category, setCategory] = useState<number>(DOCUMENT_CATEGORIES[0].value);
  const [drawingCode, setDrawingCode] = useState('');
  const [notes, setNotes] = useState('');
  const [uploading, setUploading] = useState(false);
  const [uploadError, setUploadError] = useState<string | null>(null);
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  const isDrawing = DOCUMENT_CATEGORIES.find((c) => c.value === category)?.isDrawing ?? false;

  const loadAll = useCallback(async () => {
    if (!selectedSiteId) return;
    setError(null);
    try {
      const [boqData, docList] = await Promise.all([
        apiRequest<BoqResponse>(`/api/sites/${selectedSiteId}/boq`),
        apiRequest<SiteDocumentItem[]>(
          `/api/sites/${selectedSiteId}/documents?currentDrawingsOnly=${currentDrawingsOnly}`
        )
      ]);
      setBoq(boqData);
      setDocs(docList);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load BOQ and documents.');
    }
  }, [selectedSiteId, currentDrawingsOnly]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  function resetUploadModal() {
    setFile(null);
    setCategory(DOCUMENT_CATEGORIES[0].value);
    setDrawingCode('');
    setNotes('');
    setUploadError(null);
    if (fileInputRef.current) {
      fileInputRef.current.value = '';
    }
  }

  function closeUploadModal() {
    if (uploading) return;
    setShowUpload(false);
    resetUploadModal();
  }

  function handleFileChange(e: ChangeEvent<HTMLInputElement>) {
    setUploadError(null);
    setFile(e.target.files?.[0] ?? null);
  }

  async function handleExportBoq() {
    if (!selectedSiteId) return;
    setError(null);
    setNotice(null);
    try {
      await downloadProtectedFile(
        `/api/sites/${selectedSiteId}/exports/boq.xlsx`,
        `${selectedSite?.siteCode ?? 'site'}_boq.xlsx`
      );
      setNotice('BOQ workbook downloaded.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to export BOQ workbook.');
    }
  }

  async function openDocument(docId: string, fileName: string) {
  if (!selectedSiteId) return;
  setError(null);
  try {
    await openProtectedFile(
      `/api/sites/${selectedSiteId}/documents/${docId}/download?inline=true`,
      fileName
    );
  } catch (err) {
    setError(err instanceof Error ? err.message : 'Could not open document.');
  }
}

async function downloadDocument(docId: string, fileName: string) {
  if (!selectedSiteId) return;
  setError(null);
  try {
    await downloadProtectedFile(
      `/api/sites/${selectedSiteId}/documents/${docId}/download?inline=false`,
      fileName
    );
  } catch (err) {
    setError(err instanceof Error ? err.message : 'Could not download document.');
  }
}

  async function handleUploadSubmit(e: FormEvent) {
    e.preventDefault();
    if (!selectedSiteId || !file) {
      setUploadError('Select a file to upload.');
      return;
    }
    if (isDrawing && !drawingCode.trim()) {
      setUploadError('Drawing code is required for drawings.');
      return;
    }

    setUploading(true);
    setUploadError(null);
    setNotice(null);

    try {
      const formData = new FormData();
      formData.append('file', file);
      formData.append('category', String(category));
      if (isDrawing) {
        formData.append('drawingCode', drawingCode.trim().toUpperCase());
      }
      if (notes.trim()) {
        formData.append('notes', notes.trim());
      }

      const res = await apiRequest<UploadedDocumentResponse>(
        `/api/sites/${selectedSiteId}/documents/upload`,
        { method: 'POST', body: formData }
      );

      const revTag = res.drawingCode && res.revisionNumber
        ? ` (${res.drawingCode} Rev ${res.revisionNumber})`
        : '';

      setUploading(false);
      setShowUpload(false);
      resetUploadModal();
      setNotice(`Uploaded ${res.fileName}${revTag}.`);
      await loadAll();
    } catch (err) {
      setUploadError(err instanceof Error ? err.message : 'Document upload failed.');
    } finally {
      setUploading(false);
    }
  }

  return (
    <>
      <div className="page-header">
        <div>
          <h1>BOQ & Site Documents</h1>
          <p>{selectedSite?.name} · Planned quantities, rates & revision-controlled drawings</p>
        </div>
        <div className="btn-group">
          <button type="button" className="btn" onClick={() => void handleExportBoq()}>
            <Download size={15} /> Export boq.xlsx
          </button>
          {canUpload && (
            <button type="button" className="btn btn-primary" onClick={() => setShowUpload(true)}>
              <Upload size={15} /> Upload Document
            </button>
          )}
        </div>
      </div>

      {error && (
        <div className="alert alert-error">
          <span>{error}</span>
          <button type="button" className="btn btn-sm" onClick={() => setError(null)}>Dismiss</button>
        </div>
      )}
      {notice && (
        <div className="alert alert-ok">
          <span>{notice}</span>
          <button type="button" className="btn btn-sm" onClick={() => setNotice(null)}>OK</button>
        </div>
      )}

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
          <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, fontSize: 12.5, cursor: 'pointer' }}>
            <input
              type="checkbox"
              checked={currentDrawingsOnly}
              onChange={(e) => setCurrentDrawingsOnly(e.target.checked)}
            />
            Current drawings only
          </label>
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
                <tr>
                  <td colSpan={6} className="empty-state">
                    No matching files found. Use Upload Document to upload drawings, challans, or site photos.
                  </td>
                </tr>
              ) : docs.map((d) => (
                <tr key={d.id}>
                  <td>
                    {d.fileName}
                    {d.notes && <div className="kpi-sub">{d.notes}</div>}
                  </td>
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
                    <div className="btn-group">
                      <button type="button" className="btn btn-sm" onClick={() => void openDocument(d.id, d.fileName)}>
                        <ExternalLink size={13} /> Open
                      </button>
                      <button type="button" className="btn btn-sm" title="Download" onClick={() => void downloadDocument(d.id, d.fileName)}>
                        <Download size={13} />
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      {showUpload && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Upload Site Document</h3>
              <button type="button" className="btn btn-sm" onClick={closeUploadModal} disabled={uploading}>
                <X size={15} />
              </button>
            </div>

            {uploadError && (
              <div className="alert alert-error" style={{ marginBottom: 12 }}>
                {uploadError}
              </div>
            )}

            <form onSubmit={handleUploadSubmit}>
              <div className="field">
                <label htmlFor="doc-file">File (PDF, JPEG, PNG, WEBP — max 50 MB)</label>
                <input
                  id="doc-file"
                  ref={fileInputRef}
                  type="file"
                  accept=".pdf,.jpg,.jpeg,.png,.webp"
                  className="input"
                  onChange={handleFileChange}
                  disabled={uploading}
                  required
                />
                {file && (
                  <div className="kpi-sub">
                    {file.name} · {formatBytes(file.size)} · {file.type || 'unknown type'}
                  </div>
                )}
              </div>

              <div className="form-grid">
                <div className="field">
                  <label htmlFor="doc-category">Category</label>
                  <select
                    id="doc-category"
                    className="select"
                    value={category}
                    onChange={(e) => setCategory(Number(e.target.value))}
                    disabled={uploading}
                  >
                    {DOCUMENT_CATEGORIES.map((c) => (
                      <option key={c.value} value={c.value}>{c.label}</option>
                    ))}
                  </select>
                </div>

                {isDrawing && (
                  <div className="field">
                    <label htmlFor="doc-drawing-code">Drawing Code</label>
                    <input
                      id="doc-drawing-code"
                      className="input"
                      value={drawingCode}
                      onChange={(e) => setDrawingCode(e.target.value)}
                      placeholder="STR-TWR-A-01"
                      disabled={uploading}
                      required
                    />
                    <div className="kpi-sub">
                      Revision auto-increments (previous Current becomes Superseded).
                    </div>
                  </div>
                )}
              </div>

              <div className="field">
                <label htmlFor="doc-notes">Notes (optional)</label>
                <textarea
                  id="doc-notes"
                  className="textarea"
                  value={notes}
                  onChange={(e) => setNotes(e.target.value)}
                  placeholder="For-construction revision, delivery challan #CH-9001, etc."
                  disabled={uploading}
                />
              </div>

              <div className="form-actions">
                <button type="button" className="btn" onClick={closeUploadModal} disabled={uploading}>
                  Cancel
                </button>
                <button type="submit" className="btn btn-primary" disabled={uploading || !file}>
                  <Upload size={15} />
                  {uploading ? 'Uploading...' : 'Upload to Storage'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}