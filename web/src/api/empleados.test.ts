import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { actualizar, crear, type DatosEmpleado, type Empleado, eliminar, listar } from './empleados';

const datos: DatosEmpleado = {
  nombre: 'Ana López',
  telefono: '55 1234 5678',
  puesto: 'Analista',
  fechaIngreso: '2024-01-15',
};
const ana: Empleado = { ...datos, id: 7, telefono: '5512345678', huella: 'abc-123' };

const servidor = vi.fn<typeof fetch>();
const consola = vi.spyOn(console, 'error');

/** Las tres operaciones que cambian algo. */
const cambios = [
  ['crear', () => crear(datos)],
  ['actualizar', () => actualizar(ana, datos)],
  ['eliminar', () => eliminar(ana)],
] as const;

beforeEach(() => {
  vi.stubGlobal('fetch', servidor);
  consola.mockImplementation(() => {});
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.resetAllMocks();
});

function responde(estado: number, cuerpo?: unknown) {
  const contenido = cuerpo === undefined ? null : typeof cuerpo === 'string' ? cuerpo : JSON.stringify(cuerpo);
  servidor.mockResolvedValue(new Response(contenido, { status: estado }));
}

function problema(estado: number, extra: object = {}) {
  responde(estado, { title: 'Título', status: estado, detail: 'Lo que dijo el servidor.', traceId: 'R-1', ...extra });
}

function enviado() {
  const [direccion, opciones] = servidor.mock.calls[0] ?? [];
  return { direccion, metodo: opciones?.method, encabezados: opciones?.headers, cuerpo: opciones?.body };
}

describe('lo que se envía', () => {
  it('listar no lleva cuerpo ni huella', async () => {
    responde(200, [ana]);

    expect(await listar()).toEqual({ bien: true, valor: [ana] });
    expect(enviado()).toEqual({
      direccion: '/api/empleados',
      metodo: 'GET',
      encabezados: { Accept: 'application/json' },
      cuerpo: null,
    });
  });

  it('crear lleva los datos como JSON', async () => {
    responde(201, ana);

    expect(await crear(datos)).toEqual({ bien: true, valor: ana });
    expect(enviado()).toEqual({
      direccion: '/api/empleados',
      metodo: 'POST',
      encabezados: { Accept: 'application/json', 'Content-Type': 'application/json' },
      cuerpo: JSON.stringify(datos),
    });
  });

  it('actualizar lleva la huella de lo que se estaba viendo', async () => {
    responde(200, ana);

    expect(await actualizar(ana, datos)).toEqual({ bien: true, valor: ana });
    expect(enviado()).toEqual({
      direccion: '/api/empleados/7',
      metodo: 'PUT',
      encabezados: { Accept: 'application/json', 'Content-Type': 'application/json', 'If-Match': '"abc-123"' },
      cuerpo: JSON.stringify(datos),
    });
  });

  it('eliminar también lleva la huella', async () => {
    responde(204);

    expect(await eliminar(ana)).toEqual({ bien: true, valor: undefined });
    expect(enviado()).toEqual({
      direccion: '/api/empleados/7',
      metodo: 'DELETE',
      encabezados: { Accept: 'application/json', 'If-Match': '"abc-123"' },
      cuerpo: null,
    });
  });

  it('nunca se guarda una copia en el navegador', async () => {
    responde(200, []);
    await listar();

    expect(servidor.mock.calls[0]?.[1]?.cache).toBe('no-store');
  });
});

describe('lo que el servidor rechaza', () => {
  it('los datos por corregir llegan con el nombre de su campo', async () => {
    problema(400, { errors: { nombre: ['El nombre es obligatorio.'], telefono: ['Faltan dígitos.'], otro: ['x'] } });

    expect(await crear(datos)).toEqual({
      bien: false,
      falla: {
        tipo: 'datos',
        mensaje: 'Lo que dijo el servidor.',
        campos: { nombre: 'El nombre es obligatorio.', telefono: 'Faltan dígitos.' },
      },
    });
  });

  it('si alguien lo cambió antes, dice cómo quedó', async () => {
    const actual = { ...ana, puesto: 'Gerente', huella: 'otra' };
    problema(412, { empleado: actual });

    expect(await actualizar(ana, datos)).toEqual({
      bien: false,
      falla: { tipo: 'cambioAntes', mensaje: 'Lo que dijo el servidor.', actual },
    });
  });

  it.each([
    [404, 'noExiste'],
    [409, 'repetido'],
    [400, 'inesperada'],
    [413, 'inesperada'],
    [429, 'pasajera'],
    [503, 'pasajera'],
  ])('un %i es una falla «%s», con el mensaje del servidor', async (estado, tipo) => {
    problema(estado);

    expect(await actualizar(ana, datos)).toEqual({ bien: false, falla: { tipo, mensaje: 'Lo que dijo el servidor.' } });
  });

  it.each([400, 404, 409, 412, 429])('un %i que no viene de nuestra API no se cree', async (estado) => {
    responde(estado, '<html>Not Found</html>');

    expect(await actualizar(ana, datos)).toMatchObject({ bien: false, falla: { tipo: 'inesperada' } });
  });

  it('un 412 sin el empleado no se inventa cómo quedó', async () => {
    problema(412);

    expect(await actualizar(ana, datos)).toMatchObject({ bien: false, falla: { tipo: 'inesperada' } });
  });
});

describe('cuando no se sabe qué pasó', () => {
  it.each(cambios)('al %s sin red, no dice que falló ni que se guardó', async (_, cambiar) => {
    servidor.mockRejectedValue(new TypeError('Failed to fetch'));

    expect(await cambiar()).toMatchObject({ bien: false, falla: { tipo: 'incierta' } });
  });

  it.each(cambios)('al %s, un error del servidor tampoco es seguro', async (_, cambiar) => {
    for (const estado of [500, 502, 504]) {
      problema(estado);
      expect(await cambiar()).toMatchObject({ bien: false, falla: { tipo: 'incierta' } });
    }

    responde(503, '<html>Service Unavailable</html>');
    expect(await cambiar()).toMatchObject({ bien: false, falla: { tipo: 'incierta' } });
  });

  it.each(cambios)('al %s, un «sí» que no se entiende no cuenta como guardado', async (_, cambiar) => {
    for (const cuerpo of ['<html>Inicie sesión en la red</html>', { hola: 1 }]) {
      responde(200, cuerpo);
      expect(await cambiar()).toMatchObject({ bien: false, falla: { tipo: 'incierta' } });
    }
  });

  it.each([
    ['sin red', () => servidor.mockRejectedValue(new TypeError('Failed to fetch'))],
    ['con un error del servidor', () => problema(500)],
    ['con una página en lugar de datos', () => responde(502, '<html>Bad Gateway</html>')],
  ])('al listar %s se puede reintentar: no se cambió nada', async (_, pasa) => {
    pasa();

    expect(await listar()).toMatchObject({ bien: false, falla: { tipo: 'pasajera' } });
  });

  it.each([
    ['que no es una lista', { empleados: [] }],
    ['con alguien incompleto', [ana, { id: 8, nombre: 'Eva' }]],
    ['con un Id que no es número', [{ ...ana, id: '7' }]],
    ['ilegible', 'hola'],
  ])('una lista %s no se muestra a medias', async (_, cuerpo) => {
    responde(200, cuerpo);

    expect(await listar()).toMatchObject({ bien: false, falla: { tipo: 'inesperada' } });
  });
});

describe('la espera', () => {
  /** Un servidor que acepta y nunca contesta. */
  function noContesta() {
    servidor.mockImplementation(
      (_, opciones) =>
        new Promise((_resolver, rechazar) => {
          opciones?.signal?.addEventListener('abort', () => rechazar(opciones.signal?.reason));
        }),
    );
  }

  it('se acaba a los 12 segundos', async () => {
    noContesta();
    const limite = new AbortController();
    const espera = vi.spyOn(AbortSignal, 'timeout').mockReturnValue(limite.signal);

    const pendiente = listar();
    limite.abort(new DOMException('', 'TimeoutError'));

    expect(await pendiente).toMatchObject({ bien: false, falla: { tipo: 'pasajera' } });
    expect(espera).toHaveBeenCalledWith(12_000);
  });

  it('se acaba si la pantalla que lo pidió se cierra', async () => {
    noContesta();
    const pantalla = new AbortController();

    const pendiente = listar(pantalla.signal);
    pantalla.abort();

    expect(await pendiente).toMatchObject({ bien: false });
  });
});

describe('el rastro', () => {
  it('lleva el número de rastreo y ningún dato de la persona', async () => {
    problema(500, { empleado: ana });
    await actualizar(ana, datos);
    servidor.mockRejectedValue(new TypeError('Ana López'));
    await crear(datos);

    expect(consola.mock.calls).toEqual([
      ['Falla incierta · 500 · Rastreo: R-1'],
      ['Falla incierta · sin respuesta · Rastreo: ninguno'],
    ]);
  });

  it('no se deja por lo que la persona puede corregir', async () => {
    problema(409);
    await crear(datos);

    expect(consola).not.toHaveBeenCalled();
  });
});
