/** Las reglas de `DatosEmpleado.cs`, `Texto.cs` y la vista `NombresUnicos`, con los mismos mensajes. */

export interface Datos {
  readonly nombre: string;
  readonly telefono: string;
  readonly puesto: string;
  readonly fechaIngreso: string;
}

export type Errores = Partial<Record<keyof Datos, string>>;

const LETRA = 'A-Za-zÀ-ÖØ-öø-ɏḀ-ẛẠ-ỹ';
const EMPIEZA_CON_LETRA = new RegExp(`^[${LETRA}]`);
const NOMBRE = new RegExp(`^[-${LETRA} .']*$`);
const EMPIEZA_CON_LETRA_O_NUMERO = new RegExp(`^[0-9${LETRA}]`);
const PUESTO = new RegExp(`^[-0-9${LETRA} .,/&()+#]*$`);

/** Lo que .NET considera espacio. `\s` de JavaScript incluye además U+FEFF y le falta U+0085. */
const ESPACIOS = /[\t-\r \u0085\u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000]+/g;
const NO_SE_PUEDE_UNIR = /[\ud800-\udfff\ufffe\uffff]/;

/** `hoy` es AAAA-MM-DD en la hora local. */
export function validar(crudo: Partial<Record<keyof Datos, unknown>>, hoy: string): { datos: Datos; errores: Errores } {
  const datos: Datos = {
    nombre: limpiar(crudo.nombre),
    telefono: limpiarTelefono(crudo.telefono),
    puesto: limpiar(crudo.puesto),
    fechaIngreso: typeof crudo.fechaIngreso === 'string' ? crudo.fechaIngreso : '',
  };
  const revisado = {
    nombre: revisarNombre(datos.nombre),
    telefono: revisarTelefono(datos.telefono),
    puesto: revisarPuesto(datos.puesto),
    fechaIngreso: revisarFecha(datos.fechaIngreso, hoy),
  };

  return { datos, errores: Object.fromEntries(Object.entries(revisado).filter(([, mensaje]) => mensaje !== null)) };
}

/** El nombre sin mayúsculas, acentos, signos ni orden: dos personas con el mismo resultado son la misma. */
export function sinOrden(nombre: string): string {
  return nombre
    .normalize('NFD')
    .replace(/n\u0303/gi, 'ñ')
    .replace(/\p{M}/gu, '')
    .toLowerCase()
    .split(/[ .'’-]+/)
    .filter((palabra) => palabra !== '')
    .sort()
    .join(' ');
}

function limpiar(texto: unknown): string {
  if (typeof texto !== 'string') {
    return '';
  }
  return (NO_SE_PUEDE_UNIR.test(texto) ? texto : texto.normalize('NFC'))
    .replace(ESPACIOS, ' ')
    .replace(/^ | $/g, '')
    .replace(/[‘’]/g, "'")
    .replace(/[‐‑–]/g, '-');
}

function limpiarTelefono(texto: unknown): string {
  return limpiar(texto)
    .replace(/[ \-()]/g, '')
    .replace(/^\+52([\s\S]{10})$/, '$1');
}

function revisarNombre(nombre: string): string | null {
  if (nombre === '') return 'El nombre es obligatorio.';
  if (nombre.length > 120) return 'El nombre admite hasta 120 caracteres.';
  if (!EMPIEZA_CON_LETRA.test(nombre)) return 'El nombre empieza con una letra.';
  if (!NOMBRE.test(nombre)) return 'El nombre solo admite letras, espacios, puntos, guiones y apóstrofos.';
  return nombre.includes('--') ? 'El nombre no lleva dos guiones seguidos.' : null;
}

function revisarPuesto(puesto: string): string | null {
  if (puesto === '') return 'El puesto es obligatorio.';
  if (puesto.length > 80) return 'El puesto admite hasta 80 caracteres.';
  if (!EMPIEZA_CON_LETRA_O_NUMERO.test(puesto)) return 'El puesto empieza con una letra o un número.';
  if (!PUESTO.test(puesto)) return 'El puesto solo admite letras, números, espacios y los signos . , / & ( ) + # -';
  return puesto.includes('--') ? 'El puesto no lleva dos guiones seguidos.' : null;
}

function revisarTelefono(telefono: string): string | null {
  if (telefono === '') return 'El teléfono es obligatorio.';
  if (!/^\+?[0-9]*$/.test(telefono)) {
    return 'El teléfono solo admite números, espacios, guiones, paréntesis y un + al inicio.';
  }
  if (telefono.startsWith('+') && !telefono.startsWith('+52')) {
    return /^\+[1-9][0-9]{9,14}$/.test(telefono)
      ? null
      : 'El teléfono de otro país lleva + y de 10 a 15 dígitos, con su clave.';
  }
  return /^[0-9]{10}$/.test(telefono)
    ? null
    : 'El teléfono de México lleva 10 dígitos. Si es de otro país, empieza con + y su clave.';
}

function revisarFecha(fecha: string, hoy: string): string | null {
  if (fecha === '') return 'La fecha de ingreso es obligatoria.';
  return fecha < '1900-01-01' || fecha > unAnioDespues(hoy)
    ? 'La fecha de ingreso va de 1900 a un año después de hoy.'
    : null;
}

/** Un año después del 29 de febrero es el 28, igual que en .NET. */
function unAnioDespues(hoy: string): string {
  const [anio = '', mes, dia] = hoy.split('-');
  return `${Number(anio) + 1}-${mes}-${mes === '02' && dia === '29' ? '28' : dia}`;
}
