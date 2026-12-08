import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom';
import { AuthProvider } from './context/AuthContext';
import Layout from './components/Layout';
import ProtectedRoute from './components/ProtectedRoute';
import AdminRoute from './components/AdminRoute';
import LoginPage from './pages/LoginPage';
import RegisterPage from './pages/RegisterPage';
import DashboardPage from './pages/DashboardPage';
import AnimalsPage from './pages/AnimalsPage';
import ReportsPage from './pages/ReportsPage';
import MapPage from './pages/MapPage';
import StatsPage from './pages/StatsPage';
import UsersPage from './pages/UsersPage';
import NotFoundPage from './pages/NotFoundPage';
export default function App() {
    return (<AuthProvider>
      <BrowserRouter>
        <Routes>
          <Route path="/login" element={<LoginPage />}/>
          <Route path="/register" element={<RegisterPage />}/>
          <Route element={<ProtectedRoute />}>
            <Route element={<Layout />}>
              <Route index element={<Navigate to="/dashboard" replace/>}/>
              <Route path="/dashboard" element={<DashboardPage />}/>
              <Route path="/animals" element={<AnimalsPage />}/>
              <Route path="/reports" element={<ReportsPage />}/>
              <Route path="/map" element={<MapPage />}/>
              <Route path="/stats" element={<StatsPage />}/>
              <Route path="*" element={<NotFoundPage />}/>
              <Route element={<AdminRoute />}>
                <Route path="/users" element={<UsersPage />}/>
              </Route>
            </Route>
          </Route>
        </Routes>
      </BrowserRouter>
    </AuthProvider>);
}
