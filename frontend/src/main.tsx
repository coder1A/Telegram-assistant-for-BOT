import { createRoot } from 'react-dom/client';
import { BrowserRouter, Route, Routes } from 'react-router-dom';
import { ConfirmHost } from './components/ConfirmModal';
import { ToastHost } from './components/Toast';
import { ChatsPage } from './pages/ChatsPage';
import { DashboardPage } from './pages/DashboardPage';
import { LoginPage } from './pages/LoginPage';
import { SettingsPage } from './pages/SettingsPage';
import './style.css';

createRoot(document.getElementById('root')!).render(
  <BrowserRouter>
    <Routes>
      <Route path="/dashboard" element={<DashboardPage />} />
      <Route path="/chats" element={<ChatsPage />} />
      <Route path="/settings" element={<SettingsPage />} />
      <Route path="*" element={<LoginPage />} />
    </Routes>
    <ToastHost />
    <ConfirmHost />
  </BrowserRouter>,
);
