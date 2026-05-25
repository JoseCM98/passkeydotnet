const welcomeMessage = document.querySelector('#welcomeMessage');
const backLogin = document.querySelector('#backLogin');
async function cargarSesion() {
  const response = await fetch('/api/passkeys/session');
  const data = await response.json();

  if (!data.authenticated) {
    window.location.href = '/';
    return;
  }

  welcomeMessage.textContent = `Hola ${data.username}, has iniciado sesión correctamente con una passkey.`;
}

cargarSesion().catch(() => {
  window.location.href = '/';
});

backLogin.addEventListener('click', async () => {
    try {
        const response = await fetch('/api/passkeys/logout');
        const data = await response.json();
        console.log(data)

        if (data.status === "ok") {
            window.location.href = '/';
            return;
        }
    } catch (error) {
        log(`Error al regresar: ${error.message}`);
    } finally {
        btnLogin.disabled = false;
    }
});