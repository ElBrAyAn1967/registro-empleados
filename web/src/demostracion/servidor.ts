import type { Empleado } from '../api/empleados';
import { type Datos, sinOrden, validar } from './reglas';

/**
 * Hace de API en la demostración: mismas direcciones, códigos y mensajes, sin red ni base de datos. La pantalla no sabe
 * que le contesta esto. Los datos viven en la memoria de la pestaña y no se guardan en ningún lado.
 */

const DIRECCION = '/api/empleados';

const EJEMPLOS: readonly Datos[] = [
  {
    nombre: 'Ximena Ordóñez Güemes',
    telefono: '5500000101',
    puesto: 'Coordinadora de Servicio Técnico',
    fechaIngreso: '2019-02-04',
  },
  {
    nombre: 'Íñigo Peña Zúñiga',
    telefono: '+34910000102',
    puesto: 'Técnico en Electrónica',
    fechaIngreso: '2021-08-16',
  },
  {
    nombre: 'Guadalupe Ibáñez Cortés',
    telefono: '8100000103',
    puesto: 'Analista de Soporte',
    fechaIngreso: '2022-03-01',
  },
  { nombre: 'Tomás Arriaga Muñoz', telefono: '2220000104', puesto: 'Desarrollador Web', fechaIngreso: '2024-02-29' },
  {
    nombre: 'Renata Villaseñor Quiroz',
    telefono: '9990000105',
    puesto: 'Administradora de Almacén',
    fechaIngreso: '2025-11-17',
  },
];

export function crearServidor(): typeof fetch {
  const filas = new Map<number, Empleado>();
  let ultimoId = 0;
  let version = 0;

  const guardar = (id: number, datos: Datos): Empleado => {
    const empleado = { id, ...datos, huella: `demostracion-${++version}` };
    filas.set(id, empleado);
    return empleado;
  };

  for (const ejemplo of EJEMPLOS) {
    guardar(++ultimoId, ejemplo);
  }

  return async (direccion, opciones = {}) => {
    const [, id] = /^\/api\/empleados\/(\d+)$/.exec(String(direccion)) ?? [];
    const visto = new Headers(opciones.headers).get('If-Match');
    const actual = filas.get(Number(id));

    if (opciones.method === 'GET') {
      return json(200, [...filas.values()]);
    }

    const { datos, errores } = validar(leer(opciones.body), hoy());

    if (opciones.method !== 'DELETE' && Object.keys(errores).length > 0) {
      const errors = Object.fromEntries(Object.entries(errores).map(([campo, mensaje]) => [campo, [mensaje]]));
      return problema(400, 'Revise los datos enviados.', { errors });
    }

    if (opciones.method !== 'POST') {
      if (!actual) {
        return problema(404, 'Lo que busca no existe o ya se eliminó.');
      }
      if (visto !== null && visto !== `"${actual.huella}"`) {
        const detalle = 'Otra persona modificó este registro. Revise cómo quedó y vuelva a intentarlo.';
        return problema(412, detalle, { empleado: actual });
      }
    }

    if (opciones.method === 'DELETE') {
      filas.delete(Number(id));
      return new Response(null, { status: 204 });
    }

    const buscado = sinOrden(datos.nombre);
    if ([...filas.values()].some((fila) => fila !== actual && sinOrden(fila.nombre) === buscado)) {
      return problema(409, 'Ya hay un empleado con ese nombre. No cuentan las mayúsculas, los acentos ni el orden.');
    }

    return opciones.method === 'POST' ? json(201, guardar(++ultimoId, datos)) : json(200, guardar(Number(id), datos));
  };
}

/** Desde aquí, lo que la pantalla le pide a la API lo contesta la demostración. */
export function instalar(): void {
  const red = globalThis.fetch;
  const servidor = crearServidor();
  globalThis.fetch = (direccion, opciones) =>
    String(direccion).startsWith(DIRECCION) ? servidor(direccion, opciones) : red(direccion, opciones);
}

function leer(cuerpo: unknown): Partial<Record<keyof Datos, unknown>> {
  return typeof cuerpo === 'string' ? JSON.parse(cuerpo) : {};
}

function hoy(): string {
  const ahora = new Date();
  const dos = (numero: number) => String(numero).padStart(2, '0');
  return `${ahora.getFullYear()}-${dos(ahora.getMonth() + 1)}-${dos(ahora.getDate())}`;
}

function json(estado: number, cuerpo: unknown): Response {
  return new Response(JSON.stringify(cuerpo), { status: estado, headers: { 'Content-Type': 'application/json' } });
}

function problema(status: number, detail: string, extra: object = {}): Response {
  return json(status, { status, detail, traceId: 'demostracion', ...extra });
}
