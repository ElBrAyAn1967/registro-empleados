import { expect, it } from 'vitest';
import type { Empleado } from './api/empleados';
import { coincide, fechaLegible, telefonoLegible } from './texto';

const inigo: Empleado = {
  id: 2,
  nombre: 'Íñigo Peña Zúñiga',
  telefono: '5512345678',
  puesto: 'Técnico en Electrónica',
  fechaIngreso: '2021-08-16',
  huella: 'x',
};

it.each([
  ['5512345678', '55 1234 5678'],
  ['+34910000102', '+34910000102'],
])('el teléfono %s se lee %s', (telefono, legible) => {
  expect(telefonoLegible(telefono)).toBe(legible);
});

it.each([
  ['2024-01-01', '1 ene 2024'],
  ['2024-02-29', '29 feb 2024'],
  ['1900-12-31', '31 dic 1900'],
  ['algo raro', 'algo raro'],
])('la fecha %s se lee %s, en cualquier zona horaria', (fecha, legible) => {
  expect(fechaLegible(fecha)).toBe(legible);
});

it.each(['', '  ', 'iñigo', 'INIGO', 'pena', 'zuniga inigo', 'electronica', '12345678', '1234 56', 'tec 5512'])(
  '«%s» lo encuentra',
  (busqueda) => {
    expect(coincide(inigo, busqueda)).toBe(true);
  },
);

it.each(['ana', 'inigo lopez', '99', '.*', '('])('«%s» no lo encuentra', (busqueda) => {
  expect(coincide(inigo, busqueda)).toBe(false);
});
