import { useAuth } from './AuthContext';
import { Layout, type NavTab } from './components/Layout';
import { LoginPage } from './components/LoginPage';
import { FinanceDashboard } from './components/FinanceDashboard';
import { OperationsView } from './components/OperationsView';
import { InventoryView } from './components/InventoryView';
import { BoqAndDocsView } from './components/BoqAndDocsView';
import { AuditView } from './components/AuditView';
import { useState } from 'react';

function AuthenticatedWorkspace() {
  const { session, selectedSiteId, loadingSites } = useAuth();
  const role = session?.user.role;
  const canViewFinance = role === 'Owner' || role === 'ProjectManager' || role === 'Accountant';

  const [activeTab, setActiveTab] = useState<NavTab>(canViewFinance ? 'finance' : 'operations');

  return (
    <Layout activeTab={activeTab} onSelectTab={setActiveTab} canViewFinance={canViewFinance}>
      {!selectedSiteId ? (
        <div className="card empty-state">
          {loadingSites ? 'Loading assigned sites...' : 'No construction sites are assigned to this user.'}
        </div>
      ) : (
        <>
          {activeTab === 'finance' && canViewFinance && <FinanceDashboard />}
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