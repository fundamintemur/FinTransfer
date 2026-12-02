import { Navigate, Route, Routes } from "react-router-dom";
import { useSession } from "./auth/session.tsx";
import { Shell } from "./components/Shell.tsx";
import { Spinner } from "./components/ui.tsx";
import { AccountDetailPage } from "./pages/AccountDetailPage.tsx";
import { AccountsPage } from "./pages/AccountsPage.tsx";
import { CustomersPage } from "./pages/CustomersPage.tsx";
import { DashboardPage } from "./pages/DashboardPage.tsx";
import { HistoryPage } from "./pages/HistoryPage.tsx";
import { LoginPage } from "./pages/LoginPage.tsx";
import { DepositPage, WithdrawPage } from "./pages/MoneyMovePage.tsx";
import { NotFoundPage } from "./pages/NotFoundPage.tsx";
import { ProfilePage } from "./pages/ProfilePage.tsx";
import { ReportsPage } from "./pages/ReportsPage.tsx";
import { TransferPage } from "./pages/TransferPage.tsx";

function RequireAuth() {
  const { user, ready } = useSession();
  if (!ready) {
    return <div className="p-8"><Spinner label="Oturum kontrol ediliyor" /></div>;
  }
  if (!user) {
    return <Navigate to="/giris" replace />;
  }
  return <Shell />;
}

function RequireOffice() {
  const { user } = useSession();
  if (user?.role !== "BackOffice") {
    return <Navigate to="/" replace />;
  }
  return <CustomersPage />;
}

export default function App() {
  return (
    <Routes>
      <Route path="/giris" element={<LoginPage />} />
      <Route element={<RequireAuth />}>
        <Route path="/" element={<DashboardPage />} />
        <Route path="/hesaplar" element={<AccountsPage />} />
        <Route path="/hesaplar/:accountId" element={<AccountDetailPage />} />
        <Route path="/yatirma" element={<DepositPage />} />
        <Route path="/cekme" element={<WithdrawPage />} />
        <Route path="/transfer" element={<TransferPage />} />
        <Route path="/gecmis" element={<HistoryPage />} />
        <Route path="/raporlar" element={<ReportsPage />} />
        <Route path="/profil" element={<ProfilePage />} />
        <Route path="/musteriler" element={<RequireOffice />} />
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  );
}
