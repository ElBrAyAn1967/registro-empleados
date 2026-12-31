import type { Empleado } from './api/empleados';

const FECHA = new Intl.DateTimeFormat('es-MX', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' });

/** «5512345678» se lee mejor como «55 1234 5678». Los de otro país se dejan como están. */
export function telefonoLegible(telefono: string): string {
  return telefono.replace(/^(\d{2})(\d{4})(\d{4})$/, '$1 $2 $3');
}

/** De «2024-01-15» a «15 ene 2024». Es un día del calendario, no un momento: no cambia con la zona horaria. */
export function fechaLegible(fecha: string): string {
  const dia = new Date(`${fecha}T00:00:00Z`);
  return Number.isNaN(dia.getTime()) ? fecha : FECHA.format(dia);
}

/** Todas las palabras buscadas aparecen en su nombre, puesto o teléfono, sin importar acentos, mayúsculas ni orden. */
export function coincide(empleado: Empleado, busqueda: string): boolean {
  const donde = simple(
    `${empleado.nombre} ${empleado.puesto} ${empleado.telefono} ${telefonoLegible(empleado.telefono)}`,
  );
  return simple(busqueda)
    .split(/\s+/)
    .every((palabra) => donde.includes(palabra));
}

function simple(texto: string): string {
  return texto.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase().trim();
}
