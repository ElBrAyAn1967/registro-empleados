import { useDeferredValue, useEffect, useRef, useState } from 'react';
import { Autor } from './Autor';
import type { Empleado } from './api/empleados';
import { ConfirmarEliminar } from './ConfirmarEliminar';
import { FormularioEmpleado } from './FormularioEmpleado';
import { TablaEmpleados } from './TablaEmpleados';
import { coincide } from './texto';
import { useEmpleados } from './useEmpleados';

type Abierta = { que: 'agregar' } | { que: 'editar' | 'eliminar'; empleado: Empleado };

/** La pantalla completa: la lista, el buscador y la ventana que esté abierta. */
export function RegistroEmpleados() {
  const { empleados, falla, cargando, recargar } = useEmpleados();
  const [busqueda, setBusqueda] = useState('');
  const [abierta, setAbierta] = useState<Abierta | null>(null);
  const [aviso, setAviso] = useState('');
  const titulo = useRef<HTMLHeadingElement>(null);
  const seElimino = useRef(false);

  const buscado = useDeferredValue(busqueda);
  const encontrados = empleados?.filter((empleado) => coincide(empleado, buscado)) ?? [];

  // Al cerrarse una ventana, el teclado vuelve al botón que la abrió. Si se eliminó a alguien, ese botón desaparece con
  // su fila, así que se continúa desde el título.
  useEffect(() => {
    if (abierta === null && seElimino.current) {
      seElimino.current = false;
      titulo.current?.focus();
    }
  }, [abierta]);

  function abrir(ventana: Abierta) {
    setAviso('');
    setAbierta(ventana);
  }

  function terminar(mensaje: string) {
    setAbierta(null);
    setAviso(mensaje);
    void recargar();
  }

  return (
    <>
      <main className="registro" aria-busy={cargando}>
        <header className="encabezado">
          <h1 ref={titulo} tabIndex={-1}>
            Registro de empleados
          </h1>
          <button type="button" className="principal" onClick={() => abrir({ que: 'agregar' })}>
            Agregar empleado
          </button>
        </header>

        {/* Siempre está en la página para que un lector de pantalla anuncie lo que aparezca aquí. */}
        <p role="status" className="aviso bien">
          {aviso}
        </p>

        {falla !== null && (
          <div role="alert" className="aviso mal">
            <p>
              {empleados && <strong>Esta lista puede no estar al día. </strong>}
              {falla}
            </p>
            <button type="button" onClick={() => void recargar()} disabled={cargando}>
              {cargando ? 'Reintentando…' : 'Reintentar'}
            </button>
          </div>
        )}

        {empleados === null && falla === null && (
          <p role="status" className="vacio">
            Cargando empleados…
          </p>
        )}

        {empleados?.length === 0 && (
          <div className="vacio">
            <h2>Todavía no hay empleados</h2>
            <p>Use «Agregar empleado» para registrar al primero.</p>
          </div>
        )}

        {empleados !== null && empleados.length > 0 && (
          <>
            <div className="buscador">
              <label htmlFor="busqueda">Buscar</label>
              <input
                id="busqueda"
                type="search"
                autoComplete="off"
                placeholder="Nombre, puesto o teléfono"
                value={busqueda}
                onChange={(evento) => setBusqueda(evento.target.value)}
              />
              <p role="status">
                {encontrados.length === empleados.length
                  ? cuantos(empleados.length)
                  : `${encontrados.length} de ${cuantos(empleados.length)}`}
              </p>
            </div>

            {encontrados.length === 0 ? (
              <div className="vacio">
                <h2>Nadie coincide con «{buscado.trim()}»</h2>
                <button type="button" onClick={() => setBusqueda('')}>
                  Ver a todos
                </button>
              </div>
            ) : (
              <TablaEmpleados
                empleados={encontrados}
                alEditar={(empleado) => abrir({ que: 'editar', empleado })}
                alEliminar={(empleado) => abrir({ que: 'eliminar', empleado })}
              />
            )}
          </>
        )}

        {(abierta?.que === 'agregar' || abierta?.que === 'editar') && (
          <FormularioEmpleado
            empleado={abierta.que === 'editar' ? abierta.empleado : null}
            alGuardar={(guardado) => terminar(`Se guardó a ${guardado.nombre}.`)}
            alCerrar={() => setAbierta(null)}
            alQuedarAtras={() => void recargar()}
          />
        )}

        {abierta?.que === 'eliminar' && (
          <ConfirmarEliminar
            empleado={abierta.empleado}
            alEliminar={(eliminado) => {
              seElimino.current = true;
              terminar(`Se eliminó a ${eliminado.nombre}.`);
            }}
            alCerrar={() => setAbierta(null)}
            alQuedarAtras={() => void recargar()}
          />
        )}
      </main>
      <Autor />
    </>
  );
}

function cuantos(cantidad: number): string {
  return cantidad === 1 ? '1 empleado' : `${cantidad.toLocaleString('es-MX')} empleados`;
}
