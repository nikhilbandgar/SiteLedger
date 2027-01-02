import { useState } from 'react';
import { useAuth } from './AuthContext';
import { Layout, type NavTab } from './components/Layout';
import { LoginPage } from './components/LoginPage';
import { FinanceDashboard } from './components/FinanceDashboard';
import { OperationsView } from './components/OperationsView';
import { InventoryView } from './components/InventoryView';
import { BoqAndDocsView } from './components/BoqAndDocsView';
import { AuditView } from './components/AuditView';
import { TeamAndAccessView } from './components/TeamAndAccessView';
import { ProjectsView } from './components/ProjectsView';
import { ExpenseCategoriesView } from './components/ExpenseCategoriesView';
import { AccessMatrixView } from './components/AccessMatrixView';
import { VendorsView } from './components/VendorsView';
import { VendorProcurementView } from './components/VendorProcurementView';
import { EmployeesView } from './components/EmployeesView';
import { PayrollView } from './components/PayrollView';
import { DashboardView } from './components/DashboardView';
import { EquipmentView } from './components/EquipmentView';

function AuthenticatedWorkspace() {
  const { session, selectedSiteId, loadingSites } = useAuth();
  const role = session?.user.role;
  const isOwner = role === 'Owner' || role === 'SuperAdmin';
  const canViewFinance = isOwner || role === 'ProjectManager' || role === 'Accountant';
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

  // const defaultTab: NavTab = canViewFinance
  // ? 'finance'
  // : role === 'PurchaseManager'
  //   ? 'procurement'
  //   : role === 'HrAdmin'
  //     ? 'employees'
  //     : 'operations';

  const [activeTab, setActiveTab] = useState<NavTab>('dashboard');

  const isCompanyTab =
    activeTab === 'projects' ||
    activeTab === 'categories' ||
    activeTab === 'vendors' ||
    activeTab === 'access' ||
    activeTab === 'admin' || activeTab === 'employees'
    || activeTab === 'payroll'
    || activeTab === 'dashboard'
    || activeTab === 'equipment';

  return (
    <Layout activeTab={activeTab} onSelectTab={setActiveTab} canViewFinance={canViewFinance}>
      {isCompanyTab ? (
        <>
          {activeTab === 'projects' && <ProjectsView />}
          {activeTab === 'categories' && canViewFinance && <ExpenseCategoriesView />}
          {activeTab === 'vendors' && canViewProcurement && <VendorsView />}
          {activeTab === 'access' && isOwner && <AccessMatrixView />}
          {activeTab === 'admin' && <TeamAndAccessView />}
          {activeTab === 'employees' && canViewEmployees && <EmployeesView />}
          {activeTab === 'payroll' && <PayrollView/>}
          {activeTab === 'dashboard' && ( <DashboardView selectedSiteId={selectedSiteId} onNavigate={setActiveTab} />)}
          {activeTab === 'equipment' && (
  <EquipmentView selectedSiteId={selectedSiteId} />
)}
        </>
      ) : !selectedSiteId ? (
        <div className="card empty-state">
          {loadingSites ? 'Loading assigned sites...' : 'No construction sites are assigned to this user.'}
        </div>
      ) : (
        <>
          {activeTab === 'finance' && canViewFinance && <FinanceDashboard />}
          {activeTab === 'procurement' && canViewProcurement && <VendorProcurementView />}
          {activeTab === 'operations' && <OperationsView />}
          {activeTab === 'inventory' && <InventoryView />}
          {activeTab === 'boq' && <BoqAndDocsView />}
          {activeTab === 'audit' && canViewFinance && <AuditView />}
        </>
      )}
    </Layout>
  );
}

export default function App() {
  const { session } = useAuth();

  if (!session) {
    return <LoginPage />;
  }

  return <AuthenticatedWorkspace key={session.user.id} />;
}