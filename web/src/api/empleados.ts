/**
 * Lo único que habla con el servidor. Cada función termina siempre, y siempre con una respuesta que la pantalla puede
 * mostrar: el dato, o una falla con un mensaje para la persona. Nunca lanza una excepción.
 */

export interface DatosEmpleado {
  readonly nombre: string;
  readonly telefono: string;
  readonly puesto: string;
  /** AAAA-MM-DD. */
  readonly fechaIngreso: string;
}

export interface Empleado extends DatosEmpleado {
  readonly id: number;
  /** Cambia cuando cambia cualquiera de sus datos. Con ella, el servidor sabe si alguien se adelantó. */
  readonly huella: string;
}

export type ErroresPorCampo = Partial<Record<keyof DatosEmpleado, string>>;

export type Falla = { readonly mensaje: string } & (
  | { readonly tipo: 'datos'; readonly campos: ErroresPorCampo }
  | { readonly tipo: 'repetido' | 'noExiste' }
  /** Otra persona lo cambió antes. `actual` es como quedó. */
  | { readonly tipo: 'cambioAntes'; readonly actual: Empleado }
  /** No se hizo nada: se puede reintentar. */
  | { readonly tipo: 'pasajera' }
  /** Se pidió un cambio y no se sabe si se guardó: hay que volver a leer la lista antes de repetirlo. */
  | { readonly tipo: 'incierta' }
  | { readonly tipo: 'inesperada' }
);

export type Resultado<T> = { readonly bien: true; readonly valor: T } | { readonly bien: false; readonly falla: Falla };

const DIRECCION = '/api/empleados';

/** El servidor corta a los 10 segundos; estos dos de más dejan que su respuesta llegue. */
const ESPERA_MAXIMA = 12_000;

const CAMPOS = ['nombre', 'telefono', 'puesto', 'fechaIngreso'] as const;

/** @param senal Para dejar de esperar cuando la pantalla que lo pidió ya se cerró. */
export function listar(senal?: AbortSignal): Promise<Resultado<Empleado[]>> {
  return pedir('GET', DIRECCION, esLista, { ...(senal && { senal }) });
}

/** @param senal Para dejar de esperar. El cambio pudo haber llegado, así que la falla es `incierta`. */
export function crear(datos: DatosEmpleado, senal?: AbortSignal): Promise<Resultado<Empleado>> {
  return pedir('POST', DIRECCION, esEmpleado, { datos, ...(senal && { senal }) });
}

/** @param visto El empleado como se mostraba al empezar a editar: si alguien lo cambió desde entonces, no se guarda. */
export function actualizar(visto: Empleado, datos: DatosEmpleado, senal?: AbortSignal): Promise<Resultado<Empleado>> {
  return pedir('PUT', `${DIRECCION}/${visto.id}`, esEmpleado, { datos, huella: visto.huella, ...(senal && { senal }) });
}

/** @param visto El empleado como se mostraba al pedir eliminarlo. */
export function eliminar(visto: Empleado, senal?: AbortSignal): Promise<Resultado<undefined>> {
  return pedir('DELETE', `${DIRECCION}/${visto.id}`, esNada, { huella: visto.huella, ...(senal && { senal }) });
}

interface Opciones {
  readonly datos?: DatosEmpleado;
  readonly huella?: string;
  readonly senal?: AbortSignal;
}

async function pedir<T>(
  metodo: 'GET' | 'POST' | 'PUT' | 'DELETE',
  direccion: string,
  esLoEsperado: (cuerpo: unknown) => cuerpo is T,
  { datos, huella, senal }: Opciones,
): Promise<Resultado<T>> {
  const esCambio = metodo !== 'GET';
  const limite = AbortSignal.timeout(ESPERA_MAXIMA);

  try {
    const respuesta = await fetch(direccion, {
      method: metodo,
      headers: {
        Accept: 'application/json',
        ...(datos && { 'Content-Type': 'application/json' }),
        ...(huella && { 'If-Match': `"${huella}"` }),
      },
      body: datos ? JSON.stringify(datos) : null,
      cache: 'no-store',
      signal: senal ? AbortSignal.any([limite, senal]) : limite,
    });
    const cuerpo = leer(await respuesta.text());

    if (!respuesta.ok) {
      return fallo(entender(respuesta, cuerpo, esCambio), respuesta.status, cuerpo);
    }

    return esLoEsperado(cuerpo)
      ? { bien: true, valor: cuerpo }
      : fallo(esCambio ? INCIERTA : INESPERADA, respuesta.status, cuerpo);
  } catch {
    // Sin red, o el servidor no contestó a tiempo. Si se pidió un cambio, pudo haber llegado.
    const falla = esCambio ? INCIERTA : SIN_CONEXION;
    return senal?.aborted ? { bien: false, falla } : fallo(falla);
  }
}

const SIN_CONEXION: Falla = {
  tipo: 'pasajera',
  mensaje: 'No se pudo conectar con el servidor. Revise su conexión e intente de nuevo.',
};

const INCIERTA: Falla = {
  tipo: 'incierta',
  mensaje:
    'Se perdió la respuesta del servidor y no se sabe si el cambio se guardó. Revise la lista antes de repetirlo.',
};

const INESPERADA: Falla = {
  tipo: 'inesperada',
  mensaje: 'El servidor dio una respuesta que no se esperaba. Intente de nuevo.',
};

/** Los textos de `detail` y `errors` los escribe nuestra API en español; ver `Problema.cs`. */
function entender({ status }: Response, cuerpo: unknown, esCambio: boolean): Falla {
  const mensaje = texto(cuerpo, 'detail');

  // Con 503 la API no llegó a hacer nada; con cualquier otra falla suya, no se sabe hasta dónde llegó.
  if (status >= 500 && (status !== 503 || mensaje === undefined)) {
    return esCambio ? INCIERTA : { tipo: 'pasajera', mensaje: mensaje ?? SIN_CONEXION.mensaje };
  }

  // Contestó alguien que no es nuestra API, por ejemplo la página de acceso de una red.
  if (mensaje === undefined) {
    return INESPERADA;
  }

  switch (status) {
    case 400: {
      const campos = erroresPorCampo(cuerpo);
      return Object.keys(campos).length > 0 ? { tipo: 'datos', mensaje, campos } : { tipo: 'inesperada', mensaje };
    }
    case 404:
      return { tipo: 'noExiste', mensaje };
    case 409:
      return { tipo: 'repetido', mensaje };
    case 412: {
      const actual = campo(cuerpo, 'empleado');
      return esEmpleado(actual) ? { tipo: 'cambioAntes', mensaje, actual } : INESPERADA;
    }
    case 429:
    case 503:
      return { tipo: 'pasajera', mensaje };
    default:
      return { tipo: 'inesperada', mensaje };
  }
}

/** Deja rastro para quien tenga que arreglarlo, sin los datos de nadie. */
function fallo(falla: Falla, estado?: number, cuerpo?: unknown): { bien: false; falla: Falla } {
  if (falla.tipo === 'pasajera' || falla.tipo === 'incierta' || falla.tipo === 'inesperada') {
    console.error(
      `Falla ${falla.tipo} · ${estado ?? 'sin respuesta'} · Rastreo: ${texto(cuerpo, 'traceId') ?? 'ninguno'}`,
    );
  }
  return { bien: false, falla };
}

/** Lo que no es JSON se queda como texto: así no se confunde con una respuesta vacía, que al eliminar significa «listo». */
function leer(contenido: string): unknown {
  try {
    return contenido === '' ? undefined : JSON.parse(contenido);
  } catch {
    return contenido;
  }
}

function erroresPorCampo(cuerpo: unknown): ErroresPorCampo {
  const errores = campo(cuerpo, 'errors');
  const encontrados: ErroresPorCampo = {};

  for (const nombre of CAMPOS) {
    const mensajes = campo(errores, nombre);
    if (Array.isArray(mensajes) && typeof mensajes[0] === 'string') {
      encontrados[nombre] = mensajes[0];
    }
  }
  return encontrados;
}

function campo(cuerpo: unknown, nombre: string): unknown {
  return typeof cuerpo === 'object' && cuerpo !== null ? (cuerpo as Record<string, unknown>)[nombre] : undefined;
}

function texto(cuerpo: unknown, nombre: string): string | undefined {
  const valor = campo(cuerpo, nombre);
  return typeof valor === 'string' ? valor : undefined;
}

function esEmpleado(cuerpo: unknown): cuerpo is Empleado {
  return (
    Number.isInteger(campo(cuerpo, 'id')) &&
    [...CAMPOS, 'huella'].every((nombre) => typeof campo(cuerpo, nombre) === 'string')
  );
}

function esLista(cuerpo: unknown): cuerpo is Empleado[] {
  return Array.isArray(cuerpo) && cuerpo.every(esEmpleado);
}

function esNada(cuerpo: unknown): cuerpo is undefined {
  return cuerpo === undefined;
}
