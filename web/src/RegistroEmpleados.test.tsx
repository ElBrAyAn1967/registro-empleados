// @vitest-environment jsdom
import { cleanup, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { Empleado } from './api/empleados';
import { RegistroEmpleados } from './RegistroEmpleados';

const ana: Empleado = {
  id: 1,
  nombre: 'Ana López',
  telefono: '5512345678',
  puesto: 'Analista',
  fechaIngreso: '2024-01-15',
  huella: 'h1',
};
const zoe: Empleado = { ...ana, id: 2, nombre: 'Zoé Peña', telefono: '+34910000102', puesto: 'Gerente' };

/** Lo que tiene el servidor de mentira, y lo que contesta a la próxima petición de cada tipo. */
let guardados: Empleado[];
let proxima: Partial<Record<string, () => Response | Promise<Response>>>;
const peticiones = vi.fn<(metodo: string, opciones: RequestInit) => void>();

// jsdom conoce <dialog> pero no sabe abrirlo. El teclado y el foco se revisan en un navegador real.
HTMLDialogElement.prototype.showModal = function () {
  this.open = true;
};
HTMLDialogElement.prototype.close = function () {
  this.open = false;
};

beforeEach(() => {
  guardados = [zoe, ana];
  proxima = {};
  vi.spyOn(console, 'error').mockImplementation(() => {});
  vi.stubGlobal('fetch', async (_: string, opciones: RequestInit) => {
    const metodo = opciones.method ?? 'GET';
    peticiones(metodo, opciones);
    const especial = proxima[metodo];
    delete proxima[metodo];
    return especial ? especial() : metodo === 'GET' ? json(200, guardados) : new Response(null, { status: 204 });
  });
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  peticiones.mockReset();
});

function json(estado: number, cuerpo: unknown) {
  return new Response(JSON.stringify(cuerpo), { status: estado });
}

function problema(estado: number, detail: string, extra: object = {}) {
  return () => json(estado, { status: estado, detail, traceId: 'R-1', ...extra });
}

/** Una respuesta que llega cuando la prueba lo decide. */
function pausada(respuesta: () => Response) {
  let soltar = () => {};
  const espera = new Promise<void>((resolver) => {
    soltar = resolver;
  });
  return { responder: () => espera.then(respuesta), soltar };
}

async function abrir() {
  const persona = userEvent.setup();
  render(<RegistroEmpleados />);
  await screen.findByRole('table');
  return persona;
}

const nombres = () => screen.getAllByRole('rowheader').map((celda) => celda.textContent);
const boton = (nombre: string | RegExp) => screen.getByRole('button', { name: nombre });
const campo = (nombre: string) => screen.getByLabelText<HTMLInputElement>(nombre);

async function escribir(persona: ReturnType<typeof userEvent.setup>) {
  await persona.click(boton('Agregar empleado'));
  await persona.type(campo('Nombre completo'), 'Eva Paz');
  await persona.type(campo('Teléfono'), '55 0000 0001');
  await persona.type(campo('Puesto'), 'QA');
  await persona.type(campo('Fecha de ingreso'), '2025-03-10');
}

describe('la lista', () => {
  it('muestra a todos en orden alfabético, con datos fáciles de leer', async () => {
    await abrir();

    expect(nombres()).toEqual(['Ana López', 'Zoé Peña']);
    expect(screen.getByText('55 1234 5678')).toBeDefined();
    expect(screen.getAllByText('15 ene 2024')).toHaveLength(2);
    expect(screen.getByText('2 empleados')).toBeDefined();
  });

  it('distingue cargando, vacía y con falla', async () => {
    guardados = [];
    const lenta = pausada(() => json(200, []));
    proxima = { GET: lenta.responder };
    render(<RegistroEmpleados />);

    expect(screen.getByText('Cargando empleados…')).toBeDefined();
    expect(screen.queryByText('Todavía no hay empleados')).toBeNull();

    lenta.soltar();
    expect(await screen.findByText('Todavía no hay empleados')).toBeDefined();
    expect(screen.queryByText('Cargando empleados…')).toBeNull();
  });

  it('si falla, lo dice y deja reintentar; nunca dice que no hay nadie', async () => {
    proxima = { GET: problema(503, 'No se pudo atender la solicitud.') };
    render(<RegistroEmpleados />);

    expect(within(await screen.findByRole('alert')).getByText('No se pudo atender la solicitud.')).toBeDefined();
    expect(screen.queryByText('Todavía no hay empleados')).toBeNull();
    expect(screen.queryByText('Cargando empleados…')).toBeNull();

    await userEvent.click(boton('Reintentar'));
    expect(await screen.findByRole('table')).toBeDefined();
    expect(screen.queryByRole('alert')).toBeNull();
  });

  it('busca sin acentos, y si nadie coincide ofrece ver a todos', async () => {
    const persona = await abrir();

    await persona.type(campo('Buscar'), 'pena');
    await waitFor(() => expect(nombres()).toEqual(['Zoé Peña']));
    expect(screen.getByText('1 de 2 empleados')).toBeDefined();

    await persona.type(campo('Buscar'), ' xyz');
    expect(await screen.findByText('Nadie coincide con «pena xyz»')).toBeDefined();

    await persona.click(boton('Ver a todos'));
    await waitFor(() => expect(nombres()).toHaveLength(2));
  });
});

describe('agregar', () => {
  it('guarda, lo dice y vuelve a leer la lista', async () => {
    const persona = await abrir();
    await escribir(persona);
    const eva = { ...ana, id: 3, nombre: 'Eva Paz' };
    proxima = {
      POST: () => {
        guardados = [...guardados, eva];
        return json(201, eva);
      },
    };
    await persona.click(boton('Guardar'));

    expect(await screen.findByText('Se guardó a Eva Paz.')).toBeDefined();
    await waitFor(() => expect(nombres()).toEqual(['Ana López', 'Eva Paz', 'Zoé Peña']));
    expect(screen.queryByRole('dialog')).toBeNull();
    expect(peticiones.mock.calls.find(([metodo]) => metodo === 'POST')?.[1].body).toBe(
      '{"nombre":"Eva Paz","telefono":"55 0000 0001","puesto":"QA","fechaIngreso":"2025-03-10"}',
    );
  });

  it('sin datos, señala los cuatro y va al primero, sin molestar al servidor', async () => {
    const persona = await abrir();
    await persona.click(boton('Agregar empleado'));
    await persona.click(boton('Guardar'));

    expect(screen.getAllByText(/obligatori[oa]\.$/)).toHaveLength(4);
    expect(document.activeElement).toBe(campo('Nombre completo'));
    expect(peticiones.mock.calls.map(([metodo]) => metodo)).toEqual(['GET']);
  });

  it('lo que el servidor no acepta aparece junto a su campo', async () => {
    const persona = await abrir();
    await escribir(persona);
    proxima = { POST: problema(400, 'Revise los datos.', { errors: { telefono: ['El teléfono lleva 10 dígitos.'] } }) };
    await persona.click(boton('Guardar'));

    const telefono = campo('Teléfono');
    await waitFor(() => expect(telefono.getAttribute('aria-invalid')).toBe('true'));
    const nota = document.getElementById(telefono.getAttribute('aria-describedby') ?? '');
    expect(nota?.textContent).toBe('El teléfono lleva 10 dígitos.');
    expect(document.activeElement).toBe(telefono);
    expect(campo('Nombre completo').getAttribute('aria-invalid')).toBe('false');
  });

  it.each([
    ['la base no contesta', problema(503, 'Intente de nuevo en unos minutos.'), /Intente de nuevo/],
    ['se corta la red', () => Promise.reject(new TypeError('red')), /no se sabe si el cambio se guardó/],
  ])('si %s, lo dice y conserva lo escrito', async (_, falla, mensaje) => {
    const persona = await abrir();
    await escribir(persona);
    proxima = { POST: falla };
    await persona.click(boton('Guardar'));

    expect(await screen.findByText(mensaje)).toBeDefined();
    expect(campo('Nombre completo').value).toBe('Eva Paz');
    expect(boton('Guardar')).toHaveProperty('disabled', false);
    expect(screen.queryByText(/Se guardó/)).toBeNull();
  });

  it('si ese nombre ya existe, lo dice junto al nombre y conserva lo escrito', async () => {
    const persona = await abrir();
    await escribir(persona);
    proxima = { POST: problema(409, 'Ya hay un empleado con ese nombre.') };
    await persona.click(boton('Guardar'));

    const nombre = campo('Nombre completo');
    await waitFor(() => expect(nombre.getAttribute('aria-invalid')).toBe('true'));
    const nota = document.getElementById(nombre.getAttribute('aria-describedby') ?? '');
    expect(nota?.textContent).toBe('Ya hay un empleado con ese nombre.');
    expect(document.activeElement).toBe(nombre);
    expect(nombre.value).toBe('Eva Paz');
    expect(screen.queryByText(/Se guardó/)).toBeNull();
  });

  it('mientras guarda no se manda dos veces', async () => {
    const persona = await abrir();
    await escribir(persona);
    const lenta = pausada(() => json(201, zoe));
    proxima = { POST: lenta.responder };
    await persona.click(boton('Guardar'));

    expect(boton('Guardando…')).toHaveProperty('disabled', true);
    await persona.type(campo('Puesto'), '{Enter}');
    expect(peticiones.mock.calls.filter(([metodo]) => metodo === 'POST')).toHaveLength(1);

    lenta.soltar();
    expect(await screen.findByText(/Se guardó/)).toBeDefined();
  });

  it('mientras guarda se puede dejar de esperar', async () => {
    const persona = await abrir();
    await escribir(persona);
    proxima = {
      POST: () =>
        new Promise((_, rechazar) => {
          const senal = peticiones.mock.lastCall?.[1].signal;
          senal?.addEventListener('abort', () => rechazar(senal.reason));
        }),
    };
    await persona.click(boton('Guardar'));
    await persona.click(boton('Dejar de esperar'));

    expect(await screen.findByText(/no se sabe si el cambio se guardó/)).toBeDefined();
    expect(campo('Nombre completo').value).toBe('Eva Paz');
  });
});

describe('lo escrito no se pierde sin preguntar', () => {
  const alRecargar = () => {
    const evento = new Event('beforeunload', { cancelable: true });
    window.dispatchEvent(evento);
    return evento.defaultPrevented;
  };

  it('al cancelar pregunta, y se puede seguir', async () => {
    const persona = await abrir();
    await escribir(persona);
    await persona.click(boton('Cancelar'));
    expect(screen.getByText('¿Descartar lo que escribió?')).toBeDefined();

    await persona.click(boton('Seguir escribiendo'));
    expect(campo('Nombre completo').value).toBe('Eva Paz');

    await persona.click(boton('Cancelar'));
    await persona.click(boton('Descartar'));
    expect(screen.queryByRole('dialog')).toBeNull();
  });

  it('al recargar la página avisa solo si hay algo escrito', async () => {
    const persona = await abrir();
    expect(alRecargar()).toBe(false);

    await persona.click(boton('Agregar empleado'));
    expect(alRecargar()).toBe(false);

    await persona.type(campo('Puesto'), 'Q');
    expect(alRecargar()).toBe(true);

    await persona.clear(campo('Puesto'));
    expect(alRecargar()).toBe(false);
  });

  it('sin nada escrito, se cierra sin preguntar', async () => {
    const persona = await abrir();
    await persona.click(boton('Editar a Ana López'));
    await persona.click(boton('Cancelar'));

    expect(screen.queryByRole('dialog')).toBeNull();
  });

  it('nada se guarda en el navegador', async () => {
    const persona = await abrir();
    await escribir(persona);

    expect([localStorage.length, sessionStorage.length, document.cookie]).toEqual([0, 0, '']);
  });
});

describe('editar', () => {
  it('empieza con sus datos y manda la huella de lo que se veía', async () => {
    const persona = await abrir();
    await persona.click(boton('Editar a Ana López'));
    expect(campo('Teléfono').value).toBe('55 1234 5678');
    expect(campo('Fecha de ingreso').value).toBe('2024-01-15');

    proxima = { PUT: () => json(200, { ...ana, puesto: 'QA' }) };
    await persona.clear(campo('Puesto'));
    await persona.type(campo('Puesto'), 'QA');
    await persona.click(boton('Guardar'));

    expect(await screen.findByText('Se guardó a Ana López.')).toBeDefined();
    expect(huellaEnviada('PUT')).toBe('"h1"');
  });

  it('si alguien se adelantó, muestra lo que cambió y no pisa nada hasta que la persona lo decida', async () => {
    const persona = await abrir();
    await persona.click(boton('Editar a Ana López'));
    await persona.clear(campo('Puesto'));
    await persona.type(campo('Puesto'), 'QA');
    const actual = { ...ana, puesto: 'Gerente', huella: 'h2' };
    guardados = [zoe, actual];
    proxima = { PUT: problema(412, 'Otra persona modificó este registro.', { empleado: actual }) };
    await persona.click(boton('Guardar'));

    expect(await screen.findByText('Otra persona modificó este registro.')).toBeDefined();
    expect(campo('Puesto').value).toBe('QA');
    expect(screen.getAllByText(/Ahora está guardado/).map((nota) => nota.textContent)).toEqual([
      'Ahora está guardado: Gerente',
    ]);

    proxima = { PUT: () => json(200, { ...actual, puesto: 'QA' }) };
    await persona.click(boton('Guardar lo mío'));
    expect(await screen.findByText('Se guardó a Ana López.')).toBeDefined();
    expect(huellaEnviada('PUT')).toBe('"h2"');
  });
});

describe('eliminar', () => {
  it('pregunta con el nombre, y cancelar no borra nada', async () => {
    const persona = await abrir();
    await persona.click(boton('Eliminar a Ana López'));
    const ventana = screen.getByRole('dialog', { name: '¿Eliminar a Ana López?' });
    expect(within(ventana).getByText('Analista · 55 1234 5678')).toBeDefined();

    await persona.click(boton('Cancelar'));
    expect(peticiones.mock.calls.map(([metodo]) => metodo)).toEqual(['GET']);
  });

  it('al confirmar borra, lo dice y vuelve a leer la lista', async () => {
    const persona = await abrir();
    await persona.click(boton('Eliminar a Ana López'));
    proxima = {
      DELETE: () => {
        guardados = [zoe];
        return new Response(null, { status: 204 });
      },
    };
    await persona.click(boton('Eliminar'));

    expect(await screen.findByText('Se eliminó a Ana López.')).toBeDefined();
    await waitFor(() => expect(nombres()).toEqual(['Zoé Peña']));
    expect(huellaEnviada('DELETE')).toBe('"h1"');
  });

  it('si alguien la cambió antes, enseña cómo quedó y vuelve a preguntar', async () => {
    const persona = await abrir();
    await persona.click(boton('Eliminar a Ana López'));
    const actual = { ...ana, puesto: 'Directora', huella: 'h2' };
    proxima = { DELETE: problema(412, 'Otra persona modificó este registro.', { empleado: actual }) };
    await persona.click(boton('Eliminar'));

    expect(await screen.findByText('Directora · 55 1234 5678')).toBeDefined();
    expect(screen.queryByText(/Se eliminó/)).toBeNull();

    await persona.click(boton('Eliminar'));
    expect(await screen.findByText('Se eliminó a Ana López.')).toBeDefined();
    expect(huellaEnviada('DELETE')).toBe('"h2"');
  });

  it('si ya no existe, lo dice y no ofrece borrarla otra vez', async () => {
    const persona = await abrir();
    await persona.click(boton('Eliminar a Ana López'));
    guardados = [zoe];
    proxima = { DELETE: problema(404, 'Lo que busca no existe o ya se eliminó.') };
    await persona.click(boton('Eliminar'));

    expect(await screen.findByText('Lo que busca no existe o ya se eliminó.')).toBeDefined();
    expect(screen.queryByRole('button', { name: 'Eliminar' })).toBeNull();
    await persona.click(boton('Cerrar'));
    await waitFor(() => expect(nombres()).toEqual(['Zoé Peña']));
  });

  it('si no se sabe qué pasó, no dice que se eliminó', async () => {
    const persona = await abrir();
    await persona.click(boton('Eliminar a Ana López'));
    proxima = { DELETE: () => Promise.reject(new TypeError('red')) };
    await persona.click(boton('Eliminar'));

    expect(await screen.findByText(/no se sabe si el cambio se guardó/)).toBeDefined();
    expect(screen.queryByText(/Se eliminó/)).toBeNull();
  });
});

it('dice quién la hizo y dónde está el código, también si la lista falla', async () => {
  proxima = { GET: problema(503, 'Intente de nuevo.') };
  render(<RegistroEmpleados />);
  await screen.findByRole('alert');

  const pie = within(screen.getByRole('contentinfo'));
  expect(pie.getByText('Lopez Perez Brian Jovany')).toBeDefined();
  expect(pie.getByRole('link', { name: 'brayan002150@gmail.com' }).getAttribute('href')).toBe(
    'mailto:brayan002150@gmail.com',
  );
  expect(pie.getByRole('link', { name: /github\.com/ }).getAttribute('href')).toBe(
    'https://github.com/ElBrAyAn1967/registro-empleados',
  );
});

it('si se guardó pero la lista no se pudo volver a leer, avisa que puede no estar al día', async () => {
  const persona = await abrir();
  await persona.click(boton('Eliminar a Ana López'));
  proxima = { GET: problema(503, 'Intente de nuevo.') };
  await persona.click(boton('Eliminar'));

  expect(await screen.findByText('Se eliminó a Ana López.')).toBeDefined();
  expect(await screen.findByText(/Esta lista puede no estar al día/)).toBeDefined();
});

function huellaEnviada(metodo: string) {
  const ultima = peticiones.mock.calls.findLast(([usado]) => usado === metodo);
  return new Headers(ultima?.[1].headers).get('If-Match');
}
