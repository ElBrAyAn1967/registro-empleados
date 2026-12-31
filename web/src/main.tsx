import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { AvisoDemostracion } from './demostracion/AvisoDemostracion';
import { instalar } from './demostracion/servidor';
import './estilos.css';
import './demostracion/demostracion.css';
import { RegistroEmpleados } from './RegistroEmpleados';

const raiz = document.getElementById('raiz');

if (!raiz) {
  throw new Error('Falta el elemento #raiz en index.html.');
}

instalar();

createRoot(raiz).render(
  <StrictMode>
    <AvisoDemostracion />
    <RegistroEmpleados />
  </StrictMode>,
);
