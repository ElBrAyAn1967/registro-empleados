import { type FormEvent, useEffect, useRef, useState } from 'react';
import {
  actualizar,
  crear,
  type DatosEmpleado,
  type Empleado,
  type ErroresPorCampo,
  type Falla,
} from './api/empleados';
import { CampoEmpleado } from './CampoEmpleado';
import { fechaLegible, telefonoLegible } from './texto';
import { Ventana } from './Ventana';

interface Props {
  /** A quién se edita, o `null` para agregar a alguien. */
  readonly empleado: Empleado | null;
  readonly alGuardar: (guardado: Empleado) => void;
  readonly alCerrar: () => void;
  /** Se supo que la lista de la pantalla ya no es la del servidor. */
  readonly alQuedarAtras: () => void;
}

const VACIO: DatosEmpleado = { nombre: '', telefono: '', puesto: '', fechaIngreso: '' };

/** Lo único que se revisa aquí. Las demás reglas son del servidor, y sus mensajes llegan a cada campo. */
const OBLIGATORIO: Record<keyof DatosEmpleado, string> = {
  nombre: 'El nombre es obligatorio.',
  telefono: 'El teléfono es obligatorio.',
  puesto: 'El puesto es obligatorio.',
  fechaIngreso: 'La fecha de ingreso es obligatoria.',
};

const CAMPOS = Object.keys(OBLIGATORIO) as (keyof DatosEmpleado)[];

/** Agrega o edita a alguien. Lo escrito nunca se pierde sin preguntar: ni por una falla, ni al cerrar o recargar. */
export function FormularioEmpleado({ empleado, alGuardar, alCerrar, alQuedarAtras }: Props) {
  const [inicial] = useState(() => (empleado ? comoSeEscribe(empleado) : VACIO));
  const [datos, setDatos] = useState(inicial);
  const [visto, setVisto] = useState(empleado);
  const [errores, setErrores] = useState<ErroresPorCampo>({});
  const [falla, setFalla] = useState<Falla | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [preguntando, setPreguntando] = useState(false);
  const formulario = useRef<HTMLFormElement>(null);
  const espera = useRef<AbortController>(null);

  const hayCambios = CAMPOS.some((campo) => datos[campo] !== inicial[campo]);
  const actual = falla?.tipo === 'cambioAntes' ? comoSeEscribe(falla.actual) : null;

  useEffect(() => {
    if (!hayCambios) {
      return;
    }
    const preguntar = (evento: BeforeUnloadEvent) => evento.preventDefault();
    window.addEventListener('beforeunload', preguntar);
    return () => window.removeEventListener('beforeunload', preguntar);
  }, [hayCambios]);

  async function guardar(evento: FormEvent) {
    evento.preventDefault();
    setPreguntando(false);
    setFalla(null);
    const vacios = CAMPOS.filter((campo) => datos[campo].trim() === '');
    if (vacios.length > 0) {
      senalar(Object.fromEntries(vacios.map((campo) => [campo, OBLIGATORIO[campo]])));
      return;
    }

    espera.current = new AbortController();
    setErrores({});
    setGuardando(true);
    const { signal } = espera.current;
    const resultado = await (visto ? actualizar(visto, datos, signal) : crear(datos, signal));
    setGuardando(false);

    if (resultado.bien) {
      alGuardar(resultado.valor);
      return;
    }

    setFalla(resultado.falla);
    switch (resultado.falla.tipo) {
      case 'datos':
        senalar(resultado.falla.campos);
        break;
      case 'repetido':
        senalar({ nombre: resultado.falla.mensaje });
        alQuedarAtras();
        break;
      case 'cambioAntes':
        // Ya se le mostró cómo quedó: si vuelve a guardar, es a sabiendas.
        setVisto(resultado.falla.actual);
        alQuedarAtras();
        break;
      case 'pasajera':
        break;
      default:
        alQuedarAtras();
    }
  }

  function senalar(porCorregir: ErroresPorCampo) {
    setErrores(porCorregir);
    const primero = CAMPOS.find((campo) => porCorregir[campo] !== undefined);
    formulario.current?.querySelector<HTMLInputElement>(`[name="${primero}"]`)?.focus();
  }

  function salir() {
    if (guardando) {
      espera.current?.abort();
    } else if (hayCambios) {
      setPreguntando(true);
    } else {
      alCerrar();
    }
  }

  const campo = (nombre: keyof DatosEmpleado) => ({
    nombre,
    valor: datos[nombre],
    alCambiar: (valor: string) => setDatos((antes) => ({ ...antes, [nombre]: valor })),
    error: errores[nombre],
    ahora:
      actual && actual[nombre] !== datos[nombre]
        ? nombre === 'fechaIngreso'
          ? fechaLegible(actual[nombre])
          : actual[nombre]
        : undefined,
  });

  return (
    <Ventana titulo={empleado ? 'Editar empleado' : 'Agregar empleado'} alPedirCerrar={salir}>
      <form ref={formulario} onSubmit={(evento) => void guardar(evento)} noValidate>
        {falla && falla.tipo !== 'datos' && falla.tipo !== 'repetido' && (
          <p role="alert" className="aviso mal">
            {falla.mensaje}
          </p>
        )}

        <CampoEmpleado etiqueta="Nombre completo" {...campo('nombre')} />
        <CampoEmpleado
          etiqueta="Teléfono"
          tipo="tel"
          ayuda="10 dígitos. Si es de otro país, empiece con + y su clave."
          {...campo('telefono')}
        />
        <CampoEmpleado etiqueta="Puesto" {...campo('puesto')} />
        <CampoEmpleado etiqueta="Fecha de ingreso" tipo="date" {...campo('fechaIngreso')} />

        {preguntando ? (
          <div role="alert" className="botones pregunta">
            <p>¿Descartar lo que escribió?</p>
            <button type="button" className="peligro" onClick={alCerrar}>
              Descartar
            </button>
            <button type="button" className="principal" onClick={() => setPreguntando(false)}>
              Seguir escribiendo
            </button>
          </div>
        ) : (
          <div className="botones">
            <button type="button" onClick={salir}>
              {guardando ? 'Dejar de esperar' : 'Cancelar'}
            </button>
            <button type="submit" className="principal" disabled={guardando}>
              {guardando ? 'Guardando…' : actual ? 'Guardar lo mío' : 'Guardar'}
            </button>
          </div>
        )}
      </form>
    </Ventana>
  );
}

function comoSeEscribe({ nombre, telefono, puesto, fechaIngreso }: Empleado): DatosEmpleado {
  return { nombre, telefono: telefonoLegible(telefono), puesto, fechaIngreso };
}
