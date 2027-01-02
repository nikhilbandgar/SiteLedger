import { useState, type ReactNode } from 'react';
import {
  Briefcase,
  Building2,
  ClipboardList,
  FileSpreadsheet,
  HardHat,
  IndianRupee,
  Lock,
  LogOut,
  Menu,
  Package,
  Plus,
  ShieldCheck,
  ShoppingCart,
  Store,
  Tag,
  UserCheck,
  Users,
  X,Wallet,
  LayoutDashboard,
  Truck
} from 'lucide-react';
import { useAuth } from '../AuthContext';
import { statusBadgeClass } from '../format';
import { SitesModal } from './SitesModal';

export type NavTab =
  | 'finance'
  | 'operations'
  | 'inventory'
  | 'boq'
  | 'audit'
  | 'admin'
  | 'projects'
  | 'categories'
  | 'access'
  | 'vendors'
  | 'procurement'
  | 'employees'
  | 'payroll'
  | 'dashboard'
  | 'equipment';

interface LayoutProps {
  activeTab: NavTab;
  onSelectTab: (tab: NavTab) => void;
  canViewFinance: boolean;
  children: ReactNode;
}

export function Layout({ activeTab, onSelectTab, canViewFinance, children }: LayoutProps) {
  const { session, sites, selectedSiteId, selectedSite, setSelectedSiteId, logout } = useAuth();
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [showSitesModal, setShowSitesModal] = useState(false);
  const role = session?.user.role;
  const isOwner = role === 'Owner' || role === 'SuperAdmin';
  const isManagement = isOwner || role === 'ProjectManager';
  const canViewProcurement =
    isOwner ||
    role === 'ProjectManager' ||
    role === 'PurchaseManager' ||
    role === 'Storekeeper' ||
    role === 'Accountant';
  const canViewEmployees =
    isOwner ||
    role === 'HrAdmin' ||
    role === 'ProjectManager' ||
    role === 'Accountant' ||
    role === 'SiteEngineer' ||
    role === 'Storekeeper';
    const hasFullPayroll = isOwner || role === 'HrAdmin' || role === 'Accountant';

  const items: { id: NavTab; label: string; icon: ReactNode; show: boolean }[] = [
    { id: 'dashboard', label: 'Dashboard', icon: <LayoutDashboard size={17} />, show: true },
    { id: 'projects', label: 'Projects', icon: <Briefcase size={17} />, show: true },
    { id: 'finance', label: 'Finance & Billing', icon: <IndianRupee size={17} />, show: canViewFinance },
    { id: 'operations', label: 'Field Operations', icon: <ClipboardList size={17} />, show: true },
    { id: 'inventory', label: 'Materials & Stock', icon: <Package size={17} />, show: true },
    { id: 'boq', label: 'BOQ & Documents', icon: <FileSpreadsheet size={17} />, show: true },
    { id: 'categories', label: 'Expense Categories', icon: <Tag size={17} />, show: canViewFinance },
    { id: 'audit', label: 'Audit & Integrity', icon: <ShieldCheck size={17} />, show: canViewFinance },
    { id: 'access', label: 'Role Permissions', icon: <Lock size={17} />, show: isOwner },
    { id: 'admin', label: 'Team & Access', icon: <Users size={17} />, show: isOwner },
    { id: 'vendors', label: 'Vendors', icon: <Store size={17} />, show: canViewProcurement },
    { id: 'procurement', label: 'Procurement', icon: <ShoppingCart size={17} />, show: canViewProcurement },
    { id: 'employees', label: 'Employees & HR', icon: <UserCheck size={17} />, show: canViewEmployees },
    {id: 'payroll',label: hasFullPayroll ? 'Payroll & Payslips' : 'My Payslips',icon: <Wallet size={17}/>,show: true },
    { id: 'equipment', label: 'Equipment & Fleet', icon: <Truck size={17} />, show: true },
  ];

  return (
    <div className="app-shell">
      {drawerOpen && <div className="sidebar-overlay" onClick={() => setDrawerOpen(false)} />}

      <aside className={`sidebar ${drawerOpen ? 'open' : ''}`}>
        <div className="sidebar-brand">
          <HardHat size={22} />
          <span>SiteLedger</span>
          <button
            type="button"
            className="btn btn-sm mobile-menu-btn"
            style={{ marginLeft: 'auto', background: 'transparent', color: '#fff', borderColor: 'rgba(255,255,255,0.25)' }}
            onClick={() => setDrawerOpen(false)}
          >
            <X size={16} />
          </button>
        </div>

        <div className="sidebar-company">
          {session?.company.name} ({session?.company.companyCode})
        </div>

        <nav className="nav-list">
          {items.filter((i) => i.show).map((item) => (
            <button
              key={item.id}
              type="button"
              className={`nav-btn ${activeTab === item.id ? 'active' : ''}`}
              onClick={() => {
                onSelectTab(item.id);
                setDrawerOpen(false);
              }}
            >
              {item.icon}
              <span>{item.label}</span>
            </button>
          ))}
        </nav>

        <div className="sidebar-footer">
          <div className="user-card">
            <strong>{session?.user.fullName}</strong>
            <span>{session?.user.employeeCode} · {session?.user.role}</span>
          </div>
          <button
            type="button"
            className="btn"
            style={{ width: '100%', background: 'rgba(255,255,255,0.1)', borderColor: 'rgba(255,255,255,0.2)', color: '#fff' }}
            onClick={() => void logout()}
          >
            <LogOut size={15} />
            Sign Out
          </button>
        </div>
      </aside>

      <div className="main-area">
        <header className="topbar">
          <div className="topbar-left">
            <button
              type="button"
              className="btn mobile-menu-btn"
              onClick={() => setDrawerOpen(true)}
            >
              <Menu size={17} />
            </button>
            <Building2 size={17} color="#1e3a5f" />
            <select
              className="select"
              style={{ minWidth: 240, width: 'auto', fontWeight: 600 }}
              value={selectedSiteId ?? ''}
              onChange={(e) => setSelectedSiteId(e.target.value)}
            >
              {sites.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.siteCode} — {s.name}
                </option>
              ))}
            </select>
            {selectedSite && <span className={statusBadgeClass(selectedSite.status)}>{selectedSite.status}</span>}
            {isManagement && (
              <button type="button" className="btn btn-sm" onClick={() => setShowSitesModal(true)}>
                <Plus size={14} /> Sites
              </button>
            )}
          </div>

          <div className="topbar-right">
            <span className="badge badge-info">{session?.user.role}</span>
          </div>
        </header>

        <main className="page-content">{children}</main>
      </div>

      {showSitesModal && <SitesModal onClose={() => setShowSitesModal(false)} />}
    </div>
  );
}