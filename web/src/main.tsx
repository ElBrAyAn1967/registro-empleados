import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import './estilos.css';
import { RegistroEmpleados } from './RegistroEmpleados';

const raiz = document.getElementById('raiz');

if (!raiz) {
  throw new Error('Falta el elemento #raiz en index.html.');
}

createRoot(raiz).render(
  <StrictMode>
    <RegistroEmpleados />
  </StrictMode>,
);
