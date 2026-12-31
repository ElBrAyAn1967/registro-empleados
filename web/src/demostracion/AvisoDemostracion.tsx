/** Dice qué es esto, para que nadie crea que está viendo el programa completo ni escriba datos de alguien real. */
export function AvisoDemostracion() {
  return (
    <aside className="demostracion" aria-label="Sobre esta página">
      <p>
        <strong>Demostración.</strong> Los empleados son inventados y lo que cambie se queda en esta pestaña: al
        recargar, vuelven los de ejemplo. El programa completo, con .NET y SQL Server, está en{' '}
        <a href="https://github.com/ElBrAyAn1967/registro-empleados" target="_blank" rel="noopener noreferrer">
          GitHub
        </a>
        .
      </p>
    </aside>
  );
}
