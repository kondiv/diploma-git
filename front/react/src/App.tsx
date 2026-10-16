import { RouterProvider } from 'react-router';
import { router } from './app/router';
import { AuthProvider } from './auth/AuthProvider';
import { ToastProvider } from './components/app/ToastProvider';
import { LegalProvider } from './features/legal-consent/LegalProvider';

export default function App() {
  return (
    <AuthProvider>
      <LegalProvider>
        <ToastProvider>
          <RouterProvider router={router} />
        </ToastProvider>
      </LegalProvider>
    </AuthProvider>
  );
}
