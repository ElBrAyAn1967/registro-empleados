import { beforeEach, expect, it, vi } from 'vitest';
import { actualizar, crear, eliminar, listar } from '../api/empleados';
import { crearServidor } from './servidor';

const datos = {
  nombre: 'Lopez Perez Brian Jovany',
  telefono: '55 5506 3640',
  puesto: 'Jefe',
  fechaIngreso: '2025-12-23',
};

beforeEach(() => {
  vi.stubGlobal('fetch', crearServidor());
});

it('empieza con los cinco empleados de ejemplo, y cada visita tiene los suyos', async () => {
  const lista = await listar();
  expect(lista.bien && lista.valor).toHaveLength(5);

  await crear(datos);
  vi.stubGlobal('fetch', crearServidor());
  const otraVisita = await listar();
  expect(otraVisita.bien && otraVisita.valor).toHaveLength(5);
});

it('crea, edita y elimina, con la huella de cada paso', async () => {
  const creado = await crear(datos);
  if (!creado.bien) throw new Error(creado.falla.mensaje);
  expect(creado.valor).toMatchObject({ id: 6, telefono: '5555063640' });

  const editado = await actualizar(creado.valor, { ...datos, puesto: 'Gerente' });
  if (!editado.bien) throw new Error(editado.falla.mensaje);

  expect(await actualizar(creado.valor, datos)).toMatchObject({
    falla: { tipo: 'cambioAntes', actual: editado.valor },
  });
  expect(await eliminar(creado.valor)).toMatchObject({ falla: { tipo: 'cambioAntes' } });
  expect(await eliminar(editado.valor)).toEqual({ bien: true, valor: undefined });
  expect(await eliminar(editado.valor)).toMatchObject({ falla: { tipo: 'noExiste' } });
});

it.each(['brian jovany lopez perez', 'LÓPEZ PÉREZ BRIAN JOVANY', 'lopez-perez brian jovany'])(
  '«%s» es la misma persona, aunque tenga otro teléfono',
  async (nombre) => {
    await crear(datos);

    expect(await crear({ ...datos, nombre, telefono: '5636594660' })).toMatchObject({ falla: { tipo: 'repetido' } });
  },
);

it('cambiar el orden del propio nombre sí se guarda, y la ñ es otra letra', async () => {
  const creado = await crear({ ...datos, nombre: 'Ana Peña' });
  if (!creado.bien) throw new Error(creado.falla.mensaje);

  expect(await actualizar(creado.valor, { ...datos, nombre: 'Peña Ana' })).toMatchObject({ bien: true });
  expect(await crear({ ...datos, nombre: 'Ana Pena' })).toMatchObject({ bien: true });
});

it('dice qué corregir en cada campo', async () => {
  expect(await crear({ nombre: 'Ana <b>', telefono: '123', puesto: '', fechaIngreso: '1800-01-01' })).toMatchObject({
    falla: {
      tipo: 'datos',
      campos: {
        nombre: 'El nombre solo admite letras, espacios, puntos, guiones y apóstrofos.',
        telefono: 'El teléfono de México lleva 10 dígitos. Si es de otro país, empieza con + y su clave.',
        puesto: 'El puesto es obligatorio.',
        fechaIngreso: 'La fecha de ingreso va de 1900 a un año después de hoy.',
      },
    },
  });
});
