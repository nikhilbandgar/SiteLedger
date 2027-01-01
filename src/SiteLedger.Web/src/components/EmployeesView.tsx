import { useCallback, useEffect, useState, type FormEvent } from 'react';
import {
  CheckCircle2,
  Download,
  IndianRupee,
  Pencil,
  Plus,
  Search,
  Trash2,
  X,
  XCircle
} from 'lucide-react';
import { apiRequest } from '../api';
import { useAuth } from '../AuthContext';
import { formatMoney } from '../format';

type SubTab = 'directory' | 'attendance' | 'leaves' | 'report';

interface EmployeeItem {
  id: string;
  employeeCode: string;
  fullName: string;
  designation: string;
  department: string;
  employmentType: string;
  employmentTypeValue: number;
  status: string;
  statusValue: number;
  assignedSiteId: string | null;
  assignedSiteCode: string | null;
  assignedSiteName: string | null;
  linkedUserId: string | null;
  linkedUserCode: string | null;
  isSelf: boolean;
  dateOfJoining: string;
  dateOfExit: string | null;
  phone: string | null;
  email: string | null;
  address: string | null;
  emergencyContactName: string | null;
  emergencyContactPhone: string | null;
  panNumber: string | null;
  uanNumber: string | null;
  esicNumber: string | null;
  bankName: string | null;
  bankAccountNumber: string | null;
  bankIfsc: string | null;
  notes: string | null;
  grossMonthly: number | null;
  netMonthly: number | null;
  overtimeHourlyRate: number | null;
}

interface UserLookup {
  id: string;
  employeeCode: string;
  fullName: string;
  role: string;
}

interface SalaryStructureItem {
  id: string;
  effectiveFrom: string;
  basicMonthly: number;
  hraMonthly: number;
  specialAllowanceMonthly: number;
  otherAllowanceMonthly: number;
  overtimeHourlyRate: number;
  pfEmployeeMonthly: number;
  esiEmployeeMonthly: number;
  professionalTaxMonthly: number;
  tdsMonthly: number;
  grossMonthly: number;
  totalDeductionsMonthly: number;
  netMonthly: number;
  notes: string | null;
}

interface AttendanceRecord {
  id: string;
  employeeId: string;
  statusValue: number;
  checkInTime: string | null;
  checkOutTime: string | null;
  workedHours: number;
  overtimeHours: number;
  remarks: string | null;
}

interface AttendanceDraftRow {
  employeeId: string;
  employeeCode: string;
  fullName: string;
  department: string;
  siteCode: string | null;
  isSelf: boolean;
  status: number;
  checkInTime: string;
  checkOutTime: string;
  workedHours: string;
  overtimeHours: string;
  remarks: string;
}

interface LeaveItem {
  id: string;
  leaveNumber: string;
  employeeId: string;
  employeeCode: string;
  employeeName: string;
  department: string;
  siteCode: string | null;
  leaveType: string;
  fromDate: string;
  toDate: string;
  totalDays: number;
  isHalfDay: boolean;
  reason: string;
  status: string;
  requestedByUserId: string;
  rejectionReason: string | null;
}

interface MonthlyReportRow {
  employeeId: string;
  employeeCode: string;
  fullName: string;
  designation: string;
  department: string;
  siteCode: string | null;
  presentDays: number;
  absentDays: number;
  halfDays: number;
  leaveDays: number;
  holidayDays: number;
  weekOffDays: number;
  unmarkedDays: number;
  payableDays: number;
  totalWorkedHours: number;
  totalOvertimeHours: number;
  grossMonthly: number | null;
  netMonthly: number | null;
  estimatedGrossPayable: number | null;
  estimatedNetPayable: number | null;
}

interface MonthlyReportResponse {
  year: number;
  month: number;
  daysInMonth: number;
  canViewSalary: boolean;
  totals: {
    employeeCount: number;
    presentDays: number;
    absentDays: number;
    leaveDays: number;
    overtimeHours: number;
    estimatedGrossTotal: number | null;
    estimatedNetTotal: number | null;
  };
  rows: MonthlyReportRow[];
}

const EMPLOYMENT_TYPES = [
  { value: 1, label: 'Full-Time' },
  { value: 2, label: 'Contract' },
  { value: 3, label: 'Part-Time' },
  { value: 4, label: 'Daily Wage Staff' }
];

const EMPLOYEE_STATUSES = [
  { value: 1, label: 'Active' },
  { value: 2, label: 'On Leave' },
  { value: 3, label: 'Notice Period' },
  { value: 4, label: 'Resigned' },
  { value: 5, label: 'Terminated' }
];

const ATTENDANCE_STATUSES = [
  { value: 1, label: 'Present' },
  { value: 2, label: 'Absent' },
  { value: 3, label: 'Half Day' },
  { value: 4, label: 'Leave' },
  { value: 5, label: 'Holiday' },
  { value: 6, label: 'Week Off' }
];

const LEAVE_TYPES = [
  { value: 1, label: 'Casual' },
  { value: 2, label: 'Sick' },
  { value: 3, label: 'Earned' },
  { value: 4, label: 'Loss of Pay' },
  { value: 5, label: 'Comp Off' }
];

const MONTH_NAMES = [
  'January', 'February', 'March', 'April', 'May', 'June',
  'July', 'August', 'September', 'October', 'November', 'December'
];

const todayIso = () => new Date().toISOString().slice(0, 10);
const round2 = (n: number) => Math.round((n + Number.EPSILON) * 100) / 100;

function calcHoursFromTimes(checkIn: string, checkOut: string): string {
  if (!checkIn || !checkOut) return '0';
  const [inH, inM] = checkIn.split(':').map(Number);
  const [outH, outM] = checkOut.split(':').map(Number);
  if ([inH, inM, outH, outM].some(Number.isNaN)) return '0';
  const start = inH * 60 + inM;
  const end = outH * 60 + outM;
  if (end <= start) return '0';
  return String(round2((end - start) / 60));
}

function hrBadgeClass(status: string): string {
  switch (status) {
    case 'Active':
    case 'Approved':
    case 'Present':
      return 'badge badge-success';
    case 'Pending':
    case 'OnLeave':
    case 'NoticePeriod':
    case 'HalfDay':
    case 'Leave':
      return 'badge badge-warning';
    case 'Rejected':
    case 'Absent':
    case 'Terminated':
      return 'badge badge-danger';
    default:
      return 'badge badge-neutral';
  }
}

function csvCell(v: string | number | null | undefined): string {
  const s = v == null ? '' : String(v);
  return `"${s.replace(/"/g, '""')}"`;
}

export function EmployeesView() {
  const { session, sites } = useAuth();
  const role = session?.user.role;
  const isOwner = role === 'Owner' || role === 'SuperAdmin';
  const canManageHr = isOwner || role === 'HrAdmin';
  const canViewSalary = canManageHr || role === 'Accountant';
  const canMarkTeamAttendance = canManageHr || role === 'ProjectManager' || role === 'SiteEngineer';
  const canApproveLeave = canManageHr || role === 'ProjectManager';

  const now = new Date();
  const [tab, setTab] = useState<SubTab>('directory');
  const [employees, setEmployees] = useState<EmployeeItem[]>([]);
  const [usersLookup, setUsersLookup] = useState<UserLookup[]>([]);
  const [search, setSearch] = useState('');
  const [filterSiteId, setFilterSiteId] = useState('');
  const [loading, setLoading] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Employee modal
  const [editing, setEditing] = useState<EmployeeItem | 'new' | null>(null);
  const [empCode, setEmpCode] = useState('');
  const [fullName, setFullName] = useState('');
  const [designation, setDesignation] = useState('');
  const [department, setDepartment] = useState('');
  const [empType, setEmpType] = useState(1);
  const [empStatus, setEmpStatus] = useState(1);
  const [assignedSiteId, setAssignedSiteId] = useState('');
  const [linkedUserId, setLinkedUserId] = useState('');
  const [doj, setDoj] = useState(todayIso);
  const [doe, setDoe] = useState('');
  const [phone, setPhone] = useState('');
  const [email, setEmail] = useState('');
  const [address, setAddress] = useState('');
  const [emgName, setEmgName] = useState('');
  const [emgPhone, setEmgPhone] = useState('');
  const [panNumber, setPanNumber] = useState('');
  const [uanNumber, setUanNumber] = useState('');
  const [esicNumber, setEsicNumber] = useState('');
  const [bankName, setBankName] = useState('');
  const [bankAcc, setBankAcc] = useState('');
  const [bankIfsc, setBankIfsc] = useState('');
  const [empNotes, setEmpNotes] = useState('');

  // Salary modal
  const [salaryTarget, setSalaryTarget] = useState<EmployeeItem | null>(null);
  const [salaries, setSalaries] = useState<SalaryStructureItem[]>([]);
  const [salEffective, setSalEffective] = useState(todayIso);
  const [salBasic, setSalBasic] = useState('0');
  const [salHra, setSalHra] = useState('0');
  const [salSpecial, setSalSpecial] = useState('0');
  const [salOther, setSalOther] = useState('0');
  const [salOtRate, setSalOtRate] = useState('0');
  const [salPf, setSalPf] = useState('0');
  const [salEsi, setSalEsi] = useState('0');
  const [salPt, setSalPt] = useState('0');
  const [salTds, setSalTds] = useState('0');
  const [salNotes, setSalNotes] = useState('');

  // Daily attendance state
  const [attDate, setAttDate] = useState(todayIso);
  const [attSiteId, setAttSiteId] = useState('');
  const [attRows, setAttRows] = useState<AttendanceDraftRow[]>([]);

  // Leaves state
  const [leaves, setLeaves] = useState<LeaveItem[]>([]);
  const [showLeaveModal, setShowLeaveModal] = useState(false);
  const [lvEmpId, setLvEmpId] = useState('');
  const [lvType, setLvType] = useState(1);
  const [lvFrom, setLvFrom] = useState(todayIso);
  const [lvTo, setLvTo] = useState(todayIso);
  const [lvHalfDay, setLvHalfDay] = useState(false);
  const [lvReason, setLvReason] = useState('');

  // Monthly report state
  const [repYear, setRepYear] = useState(now.getFullYear());
  const [repMonth, setRepMonth] = useState(now.getMonth() + 1);
  const [repSiteId, setRepSiteId] = useState('');
  const [report, setReport] = useState<MonthlyReportResponse | null>(null);

  const leaveEligibleEmployees = canMarkTeamAttendance
    ? employees
    : employees.filter((e) => e.isSelf);

  const loadEmployees = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const qs = new URLSearchParams();
      if (search.trim()) qs.set('search', search.trim());
      if (filterSiteId) qs.set('siteId', filterSiteId);
      const q = qs.toString();
      const data = await apiRequest<EmployeeItem[]>(`/api/employees${q ? `?${q}` : ''}`);
      setEmployees(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load employees.');
    } finally {
      setLoading(false);
    }
  }, [search, filterSiteId]);

  const loadAttendance = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const empQs = new URLSearchParams({ activeOnly: 'true' });
      const attQs = new URLSearchParams({ date: attDate });
      if (attSiteId) {
        empQs.set('siteId', attSiteId);
        attQs.set('siteId', attSiteId);
      }
      const [empList, attList] = await Promise.all([
        apiRequest<EmployeeItem[]>(`/api/employees?${empQs.toString()}`),
        apiRequest<AttendanceRecord[]>(`/api/employees/attendance?${attQs.toString()}`)
      ]);
      const byEmp = new Map(attList.map((a) => [a.employeeId, a]));
      setAttRows(
        empList.map((e) => {
          const rec = byEmp.get(e.id);
          const checkIn = rec?.checkInTime ? rec.checkInTime.slice(0, 5) : '';
          const checkOut = rec?.checkOutTime ? rec.checkOutTime.slice(0, 5) : '';
          const worked =
            rec && rec.workedHours > 0
              ? String(rec.workedHours)
              : calcHoursFromTimes(checkIn, checkOut);

          return {
            employeeId: e.id,
            employeeCode: e.employeeCode,
            fullName: e.fullName,
            department: e.department,
            siteCode: e.assignedSiteCode,
            isSelf: e.isSelf,
            status: rec?.statusValue ?? 1,
            checkInTime: checkIn,
            checkOutTime: checkOut,
            workedHours: worked,
            overtimeHours: rec ? String(rec.overtimeHours) : '0',
            remarks: rec?.remarks ?? ''
          };
        })
      );
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load attendance.');
    } finally {
      setLoading(false);
    }
  }, [attDate, attSiteId]);

  const loadLeaves = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await apiRequest<LeaveItem[]>('/api/employees/leaves');
      setLeaves(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load leaves.');
    } finally {
      setLoading(false);
    }
  }, []);

  const loadReport = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const qs = new URLSearchParams({ year: String(repYear), month: String(repMonth) });
      if (repSiteId) qs.set('siteId', repSiteId);
      const data = await apiRequest<MonthlyReportResponse>(`/api/employees/attendance/monthly-report?${qs.toString()}`);
      setReport(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load monthly report.');
    } finally {
      setLoading(false);
    }
  }, [repYear, repMonth, repSiteId]);

  useEffect(() => {
    void loadEmployees();
  }, [loadEmployees]);

  useEffect(() => {
    if (canManageHr) {
      void apiRequest<UserLookup[]>('/api/employees/users-lookup')
        .then(setUsersLookup)
        .catch(() => setUsersLookup([]));
    }
  }, [canManageHr]);

  useEffect(() => {
    if (tab === 'attendance') void loadAttendance();
    if (tab === 'leaves') void loadLeaves();
    if (tab === 'report') void loadReport();
  }, [tab, loadAttendance, loadLeaves, loadReport]);

  function openNewEmployee() {
    setEmpCode('');
    setFullName('');
    setDesignation('');
    setDepartment('Site Operations');
    setEmpType(1);
    setEmpStatus(1);
    setAssignedSiteId(filterSiteId || '');
    setLinkedUserId('');
    setDoj(todayIso());
    setDoe('');
    setPhone('');
    setEmail('');
    setAddress('');
    setEmgName('');
    setEmgPhone('');
    setPanNumber('');
    setUanNumber('');
    setEsicNumber('');
    setBankName('');
    setBankAcc('');
    setBankIfsc('');
    setEmpNotes('');
    setEditing('new');
  }

  function openEditEmployee(e: EmployeeItem) {
    setEmpCode(e.employeeCode);
    setFullName(e.fullName);
    setDesignation(e.designation);
    setDepartment(e.department);
    setEmpType(e.employmentTypeValue);
    setEmpStatus(e.statusValue);
    setAssignedSiteId(e.assignedSiteId ?? '');
    setLinkedUserId(e.linkedUserId ?? '');
    setDoj(e.dateOfJoining);
    setDoe(e.dateOfExit ?? '');
    setPhone(e.phone ?? '');
    setEmail(e.email ?? '');
    setAddress(e.address ?? '');
    setEmgName(e.emergencyContactName ?? '');
    setEmgPhone(e.emergencyContactPhone ?? '');
    setPanNumber(e.panNumber ?? '');
    setUanNumber(e.uanNumber ?? '');
    setEsicNumber(e.esicNumber ?? '');
    setBankName(e.bankName ?? '');
    setBankAcc(e.bankAccountNumber ?? '');
    setBankIfsc(e.bankIfsc ?? '');
    setEmpNotes(e.notes ?? '');
    setEditing(e);
  }

  async function handleSaveEmployee(ev: FormEvent) {
    ev.preventDefault();
    if (!editing) return;
    setBusy(true);
    setError(null);
    setNotice(null);

    const payload = {
      employeeCode: empCode.trim() || null,
      fullName: fullName.trim(),
      designation: designation.trim(),
      department: department.trim(),
      employmentType: empType,
      status: empStatus,
      assignedSiteId: assignedSiteId || null,
      linkedUserId: linkedUserId || null,
      dateOfJoining: doj,
      dateOfExit: doe || null,
      phone: phone.trim() || null,
      email: email.trim() || null,
      address: address.trim() || null,
      emergencyContactName: emgName.trim() || null,
      emergencyContactPhone: emgPhone.trim() || null,
      panNumber: panNumber.trim().toUpperCase() || null,
      uanNumber: uanNumber.trim().toUpperCase() || null,
      esicNumber: esicNumber.trim().toUpperCase() || null,
      bankName: bankName.trim() || null,
      bankAccountNumber: bankAcc.trim() || null,
      bankIfsc: bankIfsc.trim().toUpperCase() || null,
      notes: empNotes.trim() || null
    };

    try {
      if (editing === 'new') {
        const res = await apiRequest<{ employeeCode: string }>('/api/employees', {
          method: 'POST',
          body: JSON.stringify(payload)
        });
        setNotice(`Registered employee ${res.employeeCode}.`);
      } else {
        await apiRequest(`/api/employees/${editing.id}`, {
          method: 'PUT',
          body: JSON.stringify(payload)
        });
        setNotice(`Updated employee ${payload.employeeCode ?? editing.employeeCode}.`);
      }
      setEditing(null);
      await loadEmployees();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save employee.');
    } finally {
      setBusy(false);
    }
  }

  async function handleArchiveEmployee(e: EmployeeItem) {
    if (!window.confirm(`Archive employee ${e.employeeCode} — ${e.fullName}?`)) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/employees/${e.id}`, { method: 'DELETE' });
      setNotice(`Archived employee ${e.employeeCode}.`);
      await loadEmployees();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to archive employee.');
    } finally {
      setBusy(false);
    }
  }

  async function openSalaryModal(emp: EmployeeItem) {
    setSalaryTarget(emp);
    setSalEffective(todayIso());
    setSalBasic('0');
    setSalHra('0');
    setSalSpecial('0');
    setSalOther('0');
    setSalOtRate('0');
    setSalPf('0');
    setSalEsi('0');
    setSalPt('0');
    setSalTds('0');
    setSalNotes('');
    setSalaries([]);
    try {
      const list = await apiRequest<SalaryStructureItem[]>(`/api/employees/${emp.id}/salary-structures`);
      setSalaries(list);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load salary structures.');
    }
  }

  async function handleSaveSalary(ev: FormEvent) {
    ev.preventDefault();
    if (!salaryTarget) return;
    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/employees/${salaryTarget.id}/salary-structures`, {
        method: 'POST',
        body: JSON.stringify({
          effectiveFrom: salEffective,
          basicMonthly: Number(salBasic || 0),
          hraMonthly: Number(salHra || 0),
          specialAllowanceMonthly: Number(salSpecial || 0),
          otherAllowanceMonthly: Number(salOther || 0),
          overtimeHourlyRate: Number(salOtRate || 0),
          pfEmployeeMonthly: Number(salPf || 0),
          esiEmployeeMonthly: Number(salEsi || 0),
          professionalTaxMonthly: Number(salPt || 0),
          tdsMonthly: Number(salTds || 0),
          notes: salNotes.trim() || null
        })
      });
      setNotice(`Saved salary structure effective ${salEffective} for ${salaryTarget.employeeCode}.`);
      const list = await apiRequest<SalaryStructureItem[]>(`/api/employees/${salaryTarget.id}/salary-structures`);
      setSalaries(list);
      await loadEmployees();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save salary structure.');
    } finally {
      setBusy(false);
    }
  }

  function updateAttRow(idx: number, patch: Partial<AttendanceDraftRow>) {
    setAttRows((prev) =>
      prev.map((r, i) => {
        if (i !== idx) return r;
        const next = { ...r, ...patch };
        if ('checkInTime' in patch || 'checkOutTime' in patch) {
          next.workedHours = calcHoursFromTimes(next.checkInTime, next.checkOutTime);
        }
        if ('status' in patch && [2, 4, 5, 6].includes(next.status)) {
          next.checkInTime = '';
          next.checkOutTime = '';
          next.workedHours = '0';
          next.overtimeHours = '0';
        }
        return next;
      })
    );
  }

  async function handleSaveAttendance() {
    const editable = attRows.filter((r) => canMarkTeamAttendance || r.isSelf);
    if (editable.length === 0) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const res = await apiRequest<{ saved: number }>('/api/employees/attendance/bulk', {
        method: 'PUT',
        body: JSON.stringify({
          attendanceDate: attDate,
          siteId: attSiteId || null,
          items: editable.map((r) => ({
            employeeId: r.employeeId,
            status: r.status,
            checkInTime: r.checkInTime ? `${r.checkInTime}:00` : null,
            checkOutTime: r.checkOutTime ? `${r.checkOutTime}:00` : null,
            workedHours: Number(r.workedHours || 0),
            overtimeHours: Number(r.overtimeHours || 0),
            remarks: r.remarks.trim() || null
          }))
        })
      });
      setNotice(`Saved attendance for ${res.saved} employee(s) on ${attDate}.`);
      await loadAttendance();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save attendance.');
    } finally {
      setBusy(false);
    }
  }

  function openNewLeave() {
    if (leaveEligibleEmployees.length === 0) {
      setError(
        'No employee record is assigned to your sites or linked to your login account. Ask Owner/HR to set Assigned Site or Linked Login User.'
      );
      return;
    }
    const defaultEmp = leaveEligibleEmployees.find((e) => e.isSelf) ?? leaveEligibleEmployees[0];
    setLvEmpId(defaultEmp.id);
    setLvType(1);
    setLvFrom(todayIso());
    setLvTo(todayIso());
    setLvHalfDay(false);
    setLvReason('');
    setShowLeaveModal(true);
  }

  async function handleSubmitLeave(ev: FormEvent) {
    ev.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const res = await apiRequest<{ leaveNumber: string }>('/api/employees/leaves', {
        method: 'POST',
        body: JSON.stringify({
          employeeId: lvEmpId,
          leaveType: lvType,
          fromDate: lvFrom,
          toDate: lvHalfDay ? lvFrom : lvTo,
          isHalfDay: lvHalfDay,
          reason: lvReason.trim()
        })
      });
      setShowLeaveModal(false);
      setNotice(`Submitted leave request ${res.leaveNumber}.`);
      await loadLeaves();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to submit leave request.');
    } finally {
      setBusy(false);
    }
  }

  async function handleLeaveAction(leave: LeaveItem, action: 'approve' | 'reject' | 'cancel') {
    let body: string | undefined;
    if (action === 'reject') {
      const reason = window.prompt(`Rejection reason for ${leave.leaveNumber}:`);
      if (reason === null) return;
      body = JSON.stringify({ reason });
    }
    if (action === 'cancel' && !window.confirm(`Cancel leave request ${leave.leaveNumber}?`)) return;

    setBusy(true);
    setError(null);
    try {
      await apiRequest(`/api/employees/leaves/${leave.id}/${action}`, { method: 'POST', body });
      setNotice(`Updated leave ${leave.leaveNumber} (${action}).`);
      await loadLeaves();
    } catch (err) {
      setError(err instanceof Error ? err.message : `Failed to ${action} leave.`);
    } finally {
      setBusy(false);
    }
  }

  function exportReportCsv() {
    if (!report) return;
    const headers = [
      'Employee Code', 'Name', 'Designation', 'Department', 'Site',
      'Present', 'Absent', 'Half Day', 'Leave', 'Holiday', 'Week Off', 'Unmarked',
      'Payable Days', 'Worked Hrs', 'OT Hrs',
      ...(report.canViewSalary ? ['Gross Monthly', 'Net Monthly', 'Est. Gross Payable', 'Est. Net Payable'] : [])
    ];
    const lines = [
      headers.map(csvCell).join(','),
      ...report.rows.map((r) => [
        r.employeeCode, r.fullName, r.designation, r.department, r.siteCode ?? '',
        r.presentDays, r.absentDays, r.halfDays, r.leaveDays, r.holidayDays, r.weekOffDays, r.unmarkedDays,
        r.payableDays, r.totalWorkedHours, r.totalOvertimeHours,
        ...(report.canViewSalary ? [r.grossMonthly ?? '', r.netMonthly ?? '', r.estimatedGrossPayable ?? '', r.estimatedNetPayable ?? ''] : [])
      ].map(csvCell).join(','))
    ];
    const blob = new Blob([`\uFEFF${lines.join('\r\n')}`], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `attendance_${report.year}_${String(report.month).padStart(2, '0')}.csv`;
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
  }

  const salGrossPreview = round2(Number(salBasic || 0) + Number(salHra || 0) + Number(salSpecial || 0) + Number(salOther || 0));
  const salDedPreview = round2(Number(salPf || 0) + Number(salEsi || 0) + Number(salPt || 0) + Number(salTds || 0));
  const salNetPreview = round2(salGrossPreview - salDedPreview);

  const activeCount = employees.filter((e) => e.status === 'Active' || e.status === 'OnLeave').length;
  const pendingLeaves = leaves.filter((l) => l.status === 'Pending').length;
  const canSaveAnyAttendance = attRows.some((r) => canMarkTeamAttendance || r.isSelf);

  return (
    <>
      <div className="page-header">
        <div>
          <h1>Employees & Attendance</h1>
          <p>Salaried staff directory, daily attendance & overtime, leave approvals, salary structures & monthly reports</p>
        </div>
        <div className="btn-group">
          {tab === 'directory' && canManageHr && (
            <button type="button" className="btn btn-primary" disabled={busy} onClick={openNewEmployee}>
              <Plus size={15} /> Add Employee
            </button>
          )}
          {tab === 'leaves' && (
            <button type="button" className="btn btn-primary" disabled={busy} onClick={openNewLeave}>
              <Plus size={15} /> Apply Leave
            </button>
          )}
          {tab === 'report' && report && (
            <button type="button" className="btn btn-primary" onClick={exportReportCsv}>
              <Download size={15} /> Export CSV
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

      <div className="kpi-grid" style={{ marginBottom: 14 }}>
        <div className="kpi-card">
          <div className="kpi-label">Employees</div>
          <div className="kpi-value">{employees.length}</div>
          <div className="kpi-sub">{activeCount} active / on leave</div>
        </div>
        <div className="kpi-card">
          <div className="kpi-label">Pending Leaves</div>
          <div className="kpi-value">{pendingLeaves}</div>
          <div className="kpi-sub">{leaves.length} total requests</div>
        </div>
        {canViewSalary && (
          <div className="kpi-card">
            <div className="kpi-label">Monthly Gross Roll</div>
            <div className="kpi-value">{formatMoney(employees.reduce((s, e) => s + (e.grossMonthly ?? 0), 0))}</div>
            <div className="kpi-sub">Active salary structures</div>
          </div>
        )}
      </div>

      <div className="card">
        <div className="btn-group" style={{ marginBottom: 14, flexWrap: 'wrap' }}>
          <button type="button" className={`btn ${tab === 'directory' ? 'btn-primary' : ''}`} onClick={() => setTab('directory')}>
            Employees ({employees.length})
          </button>
          <button type="button" className={`btn ${tab === 'attendance' ? 'btn-primary' : ''}`} onClick={() => setTab('attendance')}>
            Daily Attendance
          </button>
          <button type="button" className={`btn ${tab === 'leaves' ? 'btn-primary' : ''}`} onClick={() => setTab('leaves')}>
            Leaves ({leaves.length})
          </button>
          <button type="button" className={`btn ${tab === 'report' ? 'btn-primary' : ''}`} onClick={() => setTab('report')}>
            Monthly Report
          </button>
        </div>

        {tab === 'directory' && (
          <>
            <div style={{ display: 'flex', gap: 8, marginBottom: 14, flexWrap: 'wrap' }}>
              <div style={{ position: 'relative', flex: '1 1 260px', maxWidth: 340 }}>
                <Search size={14} style={{ position: 'absolute', left: 10, top: 11, opacity: 0.5 }} />
                <input
                  className="input"
                  style={{ paddingLeft: 30 }}
                  placeholder="Search code, name, designation, phone..."
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                />
              </div>
              <select className="select" style={{ maxWidth: 240 }} value={filterSiteId} onChange={(e) => setFilterSiteId(e.target.value)}>
                <option value="">All Sites / HQ</option>
                {sites.map((s) => (
                  <option key={s.id} value={s.id}>{s.siteCode} — {s.name}</option>
                ))}
              </select>
            </div>

            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Code</th>
                    <th>Employee / Role</th>
                    <th>Department / Site</th>
                    <th>Joined</th>
                    {canViewSalary && <th className="num">Monthly Net</th>}
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {loading ? (
                    <tr><td colSpan={canViewSalary ? 7 : 6} className="empty-state">Loading employees...</td></tr>
                  ) : employees.length === 0 ? (
                    <tr><td colSpan={canViewSalary ? 7 : 6} className="empty-state">No employees found. Ask Owner/HR to add staff or link your login account.</td></tr>
                  ) : employees.map((e) => (
                    <tr key={e.id}>
                      <td className="mono">{e.employeeCode}</td>
                      <td>
                        <strong>{e.fullName}</strong>{' '}
                        {e.isSelf && <span className="badge badge-info">You</span>}
                        <div className="kpi-sub">{e.designation} · {e.employmentType}{e.phone ? ` · ${e.phone}` : ''}</div>
                      </td>
                      <td>
                        <div>{e.department}</div>
                        <div className="kpi-sub">{e.assignedSiteCode ? `${e.assignedSiteCode} — ${e.assignedSiteName}` : 'HQ / Unassigned'}</div>
                      </td>
                      <td>{e.dateOfJoining}</td>
                      {canViewSalary && (
                        <td className="num">
                          {e.netMonthly != null ? (
                            <>
                              <strong>{formatMoney(e.netMonthly)}</strong>
                              <div className="kpi-sub">Gross {formatMoney(e.grossMonthly ?? 0)}</div>
                            </>
                          ) : '—'}
                        </td>
                      )}
                      <td><span className={hrBadgeClass(e.status)}>{e.status}</span></td>
                      <td>
                        <div className="btn-group" style={{ flexWrap: 'wrap' }}>
                          {canViewSalary && (
                            <button type="button" className="btn btn-sm" onClick={() => void openSalaryModal(e)}>
                              <IndianRupee size={13} /> Salary
                            </button>
                          )}
                          {canManageHr && (
                            <>
                              <button type="button" className="btn btn-sm" onClick={() => openEditEmployee(e)}>
                                <Pencil size={13} /> Edit
                              </button>
                              <button type="button" className="btn btn-sm btn-danger" title="Archive" onClick={() => void handleArchiveEmployee(e)}>
                                <Trash2 size={13} />
                              </button>
                            </>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}

        {tab === 'attendance' && (
          <>
            <div style={{ display: 'flex', gap: 8, marginBottom: 14, flexWrap: 'wrap', alignItems: 'center' }}>
              <input type="date" className="input" style={{ maxWidth: 180 }} value={attDate} onChange={(e) => setAttDate(e.target.value)} />
              <select className="select" style={{ maxWidth: 240 }} value={attSiteId} onChange={(e) => setAttSiteId(e.target.value)}>
                <option value="">All Sites / HQ</option>
                {sites.map((s) => (
                  <option key={s.id} value={s.id}>{s.siteCode} — {s.name}</option>
                ))}
              </select>
              {canMarkTeamAttendance && attRows.length > 0 && (
                <button
                  type="button"
                  className="btn btn-sm"
                  disabled={busy}
                  onClick={() => setAttRows((prev) => prev.map((r) => ({ ...r, status: 1 })))}
                >
                  Mark All Present
                </button>
              )}
              {canSaveAnyAttendance && (
                <button type="button" className="btn btn-sm btn-primary" disabled={busy} onClick={() => void handleSaveAttendance()}>
                  Save Attendance ({attDate})
                </button>
              )}
            </div>

            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th>Employee</th>
                    <th>Status</th>
                    <th>In</th>
                    <th>Out</th>
                    <th>Hrs</th>
                    <th>OT Hrs</th>
                    <th>Remarks</th>
                  </tr>
                </thead>
                <tbody>
                  {loading ? (
                    <tr><td colSpan={7} className="empty-state">Loading attendance...</td></tr>
                  ) : attRows.length === 0 ? (
                    <tr><td colSpan={7} className="empty-state">No active employees found for this filter.</td></tr>
                  ) : attRows.map((row, idx) => {
                    const canEditRow = canMarkTeamAttendance || row.isSelf;
                    return (
                      <tr key={row.employeeId}>
                        <td>
                          <strong>{row.fullName}</strong>{' '}
                          {row.isSelf && <span className="badge badge-info">You</span>}
                          <div className="kpi-sub">{row.employeeCode} · {row.department}{row.siteCode ? ` · ${row.siteCode}` : ''}</div>
                        </td>
                        <td>
                          <select
                            className="select"
                            disabled={!canEditRow}
                            value={row.status}
                            onChange={(e) => updateAttRow(idx, { status: Number(e.target.value) })}
                          >
                            {ATTENDANCE_STATUSES.map((s) => <option key={s.value} value={s.value}>{s.label}</option>)}
                          </select>
                        </td>
                        <td>
                          <input
                            type="time"
                            className="input"
                            disabled={!canEditRow}
                            value={row.checkInTime}
                            onChange={(e) => updateAttRow(idx, { checkInTime: e.target.value })}
                          />
                        </td>
                        <td>
                          <input
                            type="time"
                            className="input"
                            disabled={!canEditRow}
                            value={row.checkOutTime}
                            onChange={(e) => updateAttRow(idx, { checkOutTime: e.target.value })}
                          />
                        </td>
                        <td>
                          <input
                            type="number"
                            step="0.01"
                            min="0"
                            max="24"
                            className="input"
                            style={{ width: 76 }}
                            disabled={!canEditRow}
                            value={row.workedHours}
                            onChange={(e) => updateAttRow(idx, { workedHours: e.target.value })}
                          />
                        </td>
                        <td>
                          <input
                            type="number"
                            step="0.01"
                            min="0"
                            max="16"
                            className="input"
                            style={{ width: 76 }}
                            disabled={!canEditRow}
                            value={row.overtimeHours}
                            onChange={(e) => updateAttRow(idx, { overtimeHours: e.target.value })}
                          />
                        </td>
                        <td>
                          <input
                            className="input"
                            disabled={!canEditRow}
                            value={row.remarks}
                            placeholder="Optional note"
                            onChange={(e) => updateAttRow(idx, { remarks: e.target.value })}
                          />
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </>
        )}

        {tab === 'leaves' && (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Leave #</th>
                  <th>Employee</th>
                  <th>Type / Dates</th>
                  <th className="num">Days</th>
                  <th>Reason</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr><td colSpan={7} className="empty-state">Loading leave requests...</td></tr>
                ) : leaves.length === 0 ? (
                  <tr><td colSpan={7} className="empty-state">No leave requests submitted yet.</td></tr>
                ) : leaves.map((l) => (
                  <tr key={l.id}>
                    <td className="mono">{l.leaveNumber}</td>
                    <td>
                      <strong>{l.employeeName}</strong>
                      <div className="kpi-sub">{l.employeeCode} · {l.department}{l.siteCode ? ` · ${l.siteCode}` : ''}</div>
                    </td>
                    <td>
                      <div>{l.leaveType}{l.isHalfDay ? ' (Half Day)' : ''}</div>
                      <div className="kpi-sub">{l.fromDate === l.toDate ? l.fromDate : `${l.fromDate} → ${l.toDate}`}</div>
                    </td>
                    <td className="num">{l.totalDays}</td>
                    <td>
                      <div>{l.reason}</div>
                      {l.rejectionReason && <div className="kpi-sub" style={{ color: '#b91c1c' }}>Rejected: {l.rejectionReason}</div>}
                    </td>
                    <td><span className={hrBadgeClass(l.status)}>{l.status}</span></td>
                    <td>
                      <div className="btn-group" style={{ flexWrap: 'wrap' }}>
                        {canApproveLeave && l.status === 'Pending' && (
                          <>
                            <button type="button" className="btn btn-sm btn-success" disabled={busy} onClick={() => void handleLeaveAction(l, 'approve')}>
                              <CheckCircle2 size={13} /> Approve
                            </button>
                            <button type="button" className="btn btn-sm btn-danger" disabled={busy} onClick={() => void handleLeaveAction(l, 'reject')}>
                              <XCircle size={13} /> Reject
                            </button>
                          </>
                        )}
                        {((l.status === 'Pending' && (canApproveLeave || l.requestedByUserId === session?.user.id)) ||
                          (l.status === 'Approved' && canManageHr)) && (
                          <button type="button" className="btn btn-sm" disabled={busy} onClick={() => void handleLeaveAction(l, 'cancel')}>
                            Cancel
                          </button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {tab === 'report' && (
          <>
            <div style={{ display: 'flex', gap: 8, marginBottom: 14, flexWrap: 'wrap', alignItems: 'center' }}>
              <select className="select" style={{ maxWidth: 160 }} value={repMonth} onChange={(e) => setRepMonth(Number(e.target.value))}>
                {MONTH_NAMES.map((name, i) => <option key={name} value={i + 1}>{name}</option>)}
              </select>
              <input
                type="number"
                className="input"
                style={{ width: 100 }}
                min={2000}
                max={2100}
                value={repYear}
                onChange={(e) => setRepYear(Number(e.target.value || now.getFullYear()))}
              />
              <select className="select" style={{ maxWidth: 240 }} value={repSiteId} onChange={(e) => setRepSiteId(e.target.value)}>
                <option value="">All Sites / HQ</option>
                {sites.map((s) => (
                  <option key={s.id} value={s.id}>{s.siteCode} — {s.name}</option>
                ))}
              </select>
            </div>

            {report && (
              <>
                <div className="kpi-sub" style={{ marginBottom: 10 }}>
                  {MONTH_NAMES[report.month - 1]} {report.year} ({report.daysInMonth} days) · Present: <strong>{report.totals.presentDays}</strong> · Absent: <strong>{report.totals.absentDays}</strong> · Leaves: <strong>{report.totals.leaveDays}</strong> · OT Hrs: <strong>{report.totals.overtimeHours}</strong>
                  {report.canViewSalary && report.totals.estimatedNetTotal != null && (
                    <> · Est. Net Payroll: <strong>{formatMoney(report.totals.estimatedNetTotal)}</strong></>
                  )}
                </div>

                <div className="table-wrap">
                  <table className="table">
                    <thead>
                      <tr>
                        <th>Employee</th>
                        <th className="num">P</th>
                        <th className="num">A</th>
                        <th className="num">HD</th>
                        <th className="num">L</th>
                        <th className="num">H/WO</th>
                        <th className="num">Payable</th>
                        <th className="num">OT Hrs</th>
                        {report.canViewSalary && <th className="num">Est. Gross</th>}
                        {report.canViewSalary && <th className="num">Est. Net</th>}
                      </tr>
                    </thead>
                    <tbody>
                      {loading ? (
                        <tr><td colSpan={report.canViewSalary ? 10 : 8} className="empty-state">Loading report...</td></tr>
                      ) : report.rows.length === 0 ? (
                        <tr><td colSpan={report.canViewSalary ? 10 : 8} className="empty-state">No employees active in this month.</td></tr>
                      ) : report.rows.map((r) => (
                        <tr key={r.employeeId}>
                          <td>
                            <strong>{r.fullName}</strong>
                            <div className="kpi-sub">{r.employeeCode} · {r.department}{r.siteCode ? ` · ${r.siteCode}` : ''}</div>
                          </td>
                          <td className="num">{r.presentDays}</td>
                          <td className="num">{r.absentDays}</td>
                          <td className="num">{r.halfDays}</td>
                          <td className="num">{r.leaveDays}</td>
                          <td className="num">{r.holidayDays + r.weekOffDays}</td>
                          <td className="num"><strong>{r.payableDays}</strong></td>
                          <td className="num">{r.totalOvertimeHours}</td>
                          {report.canViewSalary && <td className="num">{r.estimatedGrossPayable != null ? formatMoney(r.estimatedGrossPayable) : '—'}</td>}
                          {report.canViewSalary && <td className="num"><strong>{r.estimatedNetPayable != null ? formatMoney(r.estimatedNetPayable) : '—'}</strong></td>}
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
                {report.canViewSalary && (
                  <div className="kpi-sub" style={{ marginTop: 8 }}>
                    Estimated payable amounts prorate monthly salary across calendar days ({report.daysInMonth}) plus OT hours × hourly OT rate. Verify final statutory deductions before disbursement.
                  </div>
                )}
              </>
            )}
          </>
        )}
      </div>

      {/* Add / Edit Employee Modal */}
      {editing && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 880 }}>
            <div className="card-header">
              <h3>{editing === 'new' ? 'Add Employee' : `Edit Employee — ${editing.employeeCode}`}</h3>
              <button type="button" className="btn btn-sm" onClick={() => setEditing(null)} disabled={busy}><X size={15} /></button>
            </div>
            <form onSubmit={handleSaveEmployee}>
              <div className="form-grid">
                <div className="field">
                  <label>Employee Code (blank = auto EMP-YYYY-NNN)</label>
                  <input className="input" maxLength={32} value={empCode} onChange={(e) => setEmpCode(e.target.value)} placeholder="Auto-generated" />
                </div>
                <div className="field">
                  <label>Full Name *</label>
                  <input className="input" maxLength={160} value={fullName} onChange={(e) => setFullName(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Designation *</label>
                  <input className="input" maxLength={100} value={designation} onChange={(e) => setDesignation(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Department *</label>
                  <input className="input" maxLength={80} value={department} onChange={(e) => setDepartment(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Employment Type</label>
                  <select className="select" value={empType} onChange={(e) => setEmpType(Number(e.target.value))}>
                    {EMPLOYMENT_TYPES.map((t) => <option key={t.value} value={t.value}>{t.label}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Status</label>
                  <select className="select" value={empStatus} onChange={(e) => setEmpStatus(Number(e.target.value))}>
                    {EMPLOYEE_STATUSES.map((s) => <option key={s.value} value={s.value}>{s.label}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Assigned Site (optional)</label>
                  <select className="select" value={assignedSiteId} onChange={(e) => setAssignedSiteId(e.target.value)}>
                    <option value="">HQ / Unassigned</option>
                    {sites.map((s) => <option key={s.id} value={s.id}>{s.siteCode} — {s.name}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Linked Login User (optional)</label>
                  <select className="select" value={linkedUserId} onChange={(e) => setLinkedUserId(e.target.value)}>
                    <option value="">None</option>
                    {usersLookup.map((u) => <option key={u.id} value={u.id}>{u.employeeCode} — {u.fullName} ({u.role})</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>Date of Joining *</label>
                  <input type="date" className="input" value={doj} onChange={(e) => setDoj(e.target.value)} required />
                </div>
                <div className="field">
                  <label>Date of Exit</label>
                  <input type="date" className="input" value={doe} onChange={(e) => setDoe(e.target.value)} />
                </div>
                <div className="field">
                  <label>Phone</label>
                  <input type="tel" className="input" value={phone} onChange={(e) => setPhone(e.target.value)} />
                </div>
                <div className="field">
                  <label>Email</label>
                  <input type="email" className="input" value={email} onChange={(e) => setEmail(e.target.value)} />
                </div>
                <div className="field">
                  <label>Emergency Contact Name</label>
                  <input className="input" value={emgName} onChange={(e) => setEmgName(e.target.value)} />
                </div>
                <div className="field">
                  <label>Emergency Contact Phone</label>
                  <input type="tel" className="input" value={emgPhone} onChange={(e) => setEmgPhone(e.target.value)} />
                </div>
                <div className="field">
                  <label>PAN (10 chars)</label>
                  <input className="input mono" maxLength={10} value={panNumber} onChange={(e) => setPanNumber(e.target.value)} />
                </div>
                <div className="field">
                  <label>PF UAN</label>
                  <input className="input mono" maxLength={20} value={uanNumber} onChange={(e) => setUanNumber(e.target.value)} />
                </div>
                <div className="field">
                  <label>ESIC Number</label>
                  <input className="input mono" maxLength={24} value={esicNumber} onChange={(e) => setEsicNumber(e.target.value)} />
                </div>
                <div className="field">
                  <label>Bank Name</label>
                  <input className="input" value={bankName} onChange={(e) => setBankName(e.target.value)} />
                </div>
                <div className="field">
                  <label>Bank Account No.</label>
                  <input className="input" value={bankAcc} onChange={(e) => setBankAcc(e.target.value)} />
                </div>
                <div className="field">
                  <label>Bank IFSC</label>
                  <input className="input mono" maxLength={11} value={bankIfsc} onChange={(e) => setBankIfsc(e.target.value)} />
                </div>
              </div>
              <div className="field">
                <label>Address</label>
                <input className="input" maxLength={400} value={address} onChange={(e) => setAddress(e.target.value)} />
              </div>
              <div className="field">
                <label>Notes</label>
                <textarea className="textarea" maxLength={1000} value={empNotes} onChange={(e) => setEmpNotes(e.target.value)} />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setEditing(null)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>
                  {busy ? 'Saving...' : editing === 'new' ? 'Add Employee' : 'Save Changes'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Salary Structure Modal */}
      {salaryTarget && (
        <div className="modal-backdrop">
          <div className="modal-card" style={{ maxWidth: 820 }}>
            <div className="card-header">
              <div>
                <h3>Salary Structures — {salaryTarget.fullName}</h3>
                <div className="kpi-sub">{salaryTarget.employeeCode} · {salaryTarget.designation}</div>
              </div>
              <button type="button" className="btn btn-sm" onClick={() => setSalaryTarget(null)}><X size={15} /></button>
            </div>

            {canManageHr && (
              <form onSubmit={handleSaveSalary} style={{ marginBottom: 16 }}>
                <div className="form-grid">
                  <div className="field">
                    <label>Effective From *</label>
                    <input type="date" className="input" value={salEffective} onChange={(e) => setSalEffective(e.target.value)} required />
                  </div>
                  <div className="field">
                    <label>Basic Monthly</label>
                    <input type="number" step="0.01" min="0" className="input" value={salBasic} onChange={(e) => setSalBasic(e.target.value)} />
                  </div>
                  <div className="field">
                    <label>HRA Monthly</label>
                    <input type="number" step="0.01" min="0" className="input" value={salHra} onChange={(e) => setSalHra(e.target.value)} />
                  </div>
                  <div className="field">
                    <label>Special Allowance</label>
                    <input type="number" step="0.01" min="0" className="input" value={salSpecial} onChange={(e) => setSalSpecial(e.target.value)} />
                  </div>
                  <div className="field">
                    <label>Other Allowance</label>
                    <input type="number" step="0.01" min="0" className="input" value={salOther} onChange={(e) => setSalOther(e.target.value)} />
                  </div>
                  <div className="field">
                    <label>OT Hourly Rate</label>
                    <input type="number" step="0.01" min="0" className="input" value={salOtRate} onChange={(e) => setSalOtRate(e.target.value)} />
                  </div>
                  <div className="field">
                    <label>PF (Employee)</label>
                    <input type="number" step="0.01" min="0" className="input" value={salPf} onChange={(e) => setSalPf(e.target.value)} />
                  </div>
                  <div className="field">
                    <label>ESI (Employee)</label>
                    <input type="number" step="0.01" min="0" className="input" value={salEsi} onChange={(e) => setSalEsi(e.target.value)} />
                  </div>
                  <div className="field">
                    <label>Prof. Tax</label>
                    <input type="number" step="0.01" min="0" className="input" value={salPt} onChange={(e) => setSalPt(e.target.value)} />
                  </div>
                  <div className="field">
                    <label>TDS Monthly</label>
                    <input type="number" step="0.01" min="0" className="input" value={salTds} onChange={(e) => setSalTds(e.target.value)} />
                  </div>
                </div>
                <div className="field">
                  <label>Notes</label>
                  <input className="input" maxLength={300} value={salNotes} onChange={(e) => setSalNotes(e.target.value)} placeholder="e.g. Annual appraisal revision" />
                </div>
                <div className="kpi-sub" style={{ marginBottom: 8 }}>
                  Preview: Gross {formatMoney(salGrossPreview)} · Deductions {formatMoney(salDedPreview)} · Net <strong>{formatMoney(salNetPreview)}</strong>
                </div>
                <button type="submit" className="btn btn-primary" disabled={busy}>Add Salary Structure</button>
              </form>
            )}

            <h4>Salary History ({salaries.length})</h4>
            {salaries.length === 0 ? (
              <div className="kpi-sub">No salary structures added yet.</div>
            ) : (
              <div className="table-wrap">
                <table className="table">
                  <thead>
                    <tr><th>Effective</th><th className="num">Gross</th><th className="num">Deductions</th><th className="num">Net</th><th className="num">OT/hr</th><th>Notes</th></tr>
                  </thead>
                  <tbody>
                    {salaries.map((s) => (
                      <tr key={s.id}>
                        <td>{s.effectiveFrom}</td>
                        <td className="num">{formatMoney(s.grossMonthly)}</td>
                        <td className="num">{formatMoney(s.totalDeductionsMonthly)}</td>
                        <td className="num"><strong>{formatMoney(s.netMonthly)}</strong></td>
                        <td className="num">{formatMoney(s.overtimeHourlyRate)}</td>
                        <td>{s.notes ?? '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      )}

      {/* Apply Leave Modal */}
      {showLeaveModal && (
        <div className="modal-backdrop">
          <div className="modal-card">
            <div className="card-header">
              <h3>Apply Leave Request</h3>
              <button type="button" className="btn btn-sm" onClick={() => setShowLeaveModal(false)} disabled={busy}><X size={15} /></button>
            </div>
            <form onSubmit={handleSubmitLeave}>
              <div className="form-grid">
                <div className="field">
                  <label>Employee *</label>
                  <select className="select" value={lvEmpId} onChange={(e) => setLvEmpId(e.target.value)} required>
                    {leaveEligibleEmployees.map((e) => (
                      <option key={e.id} value={e.id}>
                        {e.employeeCode} — {e.fullName}{e.isSelf ? ' (You)' : ''}
                      </option>
                    ))}
                  </select>
                </div>
                <div className="field">
                  <label>Leave Type</label>
                  <select className="select" value={lvType} onChange={(e) => setLvType(Number(e.target.value))}>
                    {LEAVE_TYPES.map((t) => <option key={t.value} value={t.value}>{t.label}</option>)}
                  </select>
                </div>
                <div className="field">
                  <label>From Date *</label>
                  <input type="date" className="input" value={lvFrom} onChange={(e) => setLvFrom(e.target.value)} required />
                </div>
                <div className="field">
                  <label>To Date *</label>
                  <input type="date" className="input" value={lvHalfDay ? lvFrom : lvTo} disabled={lvHalfDay} onChange={(e) => setLvTo(e.target.value)} required />
                </div>
              </div>
              <div className="field">
                <label style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                  <input type="checkbox" checked={lvHalfDay} onChange={(e) => setLvHalfDay(e.target.checked)} />
                  Half-day leave (0.5 day)
                </label>
              </div>
              <div className="field">
                <label>Reason *</label>
                <textarea className="textarea" maxLength={500} value={lvReason} onChange={(e) => setLvReason(e.target.value)} required />
              </div>
              <div className="form-actions">
                <button type="button" className="btn" onClick={() => setShowLeaveModal(false)} disabled={busy}>Cancel</button>
                <button type="submit" className="btn btn-primary" disabled={busy}>Submit Leave</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </>
  );
}