const output = document.querySelector('#output');
const btnRegister = document.querySelector('#btnRegister');
const btnLogin = document.querySelector('#btnLogin');
const showRegister = document.querySelector('#showRegister');
const showLogin = document.querySelector('#showLogin');
const registerPanel = document.querySelector('#registerPanel');
const loginPanel = document.querySelector('#loginPanel');

function log(message, data) {
  output.textContent = data
    ? `${message}\n\n${JSON.stringify(data, null, 2)}`
    : message;
}

function showPanel(panel) {
  const isRegister = panel === 'register';
  registerPanel.classList.toggle('hidden', !isRegister);
  loginPanel.classList.toggle('hidden', isRegister);
  showRegister.classList.toggle('active', isRegister);
  showLogin.classList.toggle('active', !isRegister);
  log(isRegister ? 'Modo registro seleccionado.' : 'Modo inicio de sesión seleccionado.');
}

function base64UrlToArrayBuffer(base64url) {
  if (!base64url) return null;
  const base64 = base64url.replace(/-/g, '+').replace(/_/g, '/');
  const padded = base64.padEnd(base64.length + ((4 - base64.length % 4) % 4), '=');
  const binary = atob(padded);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
  return bytes.buffer;
}

function arrayBufferToBase64Url(buffer) {
  if (!buffer) return null;
  const bytes = new Uint8Array(buffer);
  let binary = '';
  for (const byte of bytes) binary += String.fromCharCode(byte);
  return btoa(binary)
    .replace(/\+/g, '-')
    .replace(/\//g, '_')
    .replace(/=/g, '');
}

function prepareCreationOptions(options) {
  const publicKey = options.publicKey ?? options;
  publicKey.challenge = base64UrlToArrayBuffer(publicKey.challenge);
  publicKey.user.id = base64UrlToArrayBuffer(publicKey.user.id);

  if (publicKey.excludeCredentials) {
    publicKey.excludeCredentials = publicKey.excludeCredentials.map((credential) => ({
      ...credential,
      id: base64UrlToArrayBuffer(credential.id),
    }));
  }

  return { publicKey };
}

function prepareRequestOptions(options) {
  const publicKey = options.publicKey ?? options;
  publicKey.challenge = base64UrlToArrayBuffer(publicKey.challenge);

  if (publicKey.allowCredentials) {
    publicKey.allowCredentials = publicKey.allowCredentials.map((credential) => ({
      ...credential,
      id: base64UrlToArrayBuffer(credential.id),
    }));
  }

  return { publicKey };
}

function serializeAttestation(credential) {
  return {
    id: credential.id,
    rawId: arrayBufferToBase64Url(credential.rawId),
    type: credential.type,
    response: {
      clientDataJSON: arrayBufferToBase64Url(credential.response.clientDataJSON),
      attestationObject: arrayBufferToBase64Url(credential.response.attestationObject),
      transports: typeof credential.response.getTransports === 'function'
        ? credential.response.getTransports()
        : [],
    },
    extensions: credential.getClientExtensionResults(),
  };
}

function serializeAssertion(credential) {
  return {
    id: credential.id,
    rawId: arrayBufferToBase64Url(credential.rawId),
    type: credential.type,
    response: {
      clientDataJSON: arrayBufferToBase64Url(credential.response.clientDataJSON),
      authenticatorData: arrayBufferToBase64Url(credential.response.authenticatorData),
      signature: arrayBufferToBase64Url(credential.response.signature),
      userHandle: arrayBufferToBase64Url(credential.response.userHandle),
    },
    extensions: credential.getClientExtensionResults(),
  };
}

async function postJson(url, body) {
  const response = await fetch(url, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });

  const data = await response.json();
  if (!response.ok || data.status === 'error') {
    throw new Error(data.errorMessage || data.message || 'Error desconocido');
  }
  return data;
}

showRegister.addEventListener('click', () => showPanel('register'));
showLogin.addEventListener('click', () => showPanel('login'));

btnRegister.addEventListener('click', async () => {
  try {
    btnRegister.disabled = true;
    log('Solicitando opciones de registro...');

    const username = document.querySelector('#registerUsername').value;
    const displayName = document.querySelector('#displayName').value;
    const authenticatorAttachment = document.querySelector('#authenticatorAttachment').value;

    const options = await postJson('/api/passkeys/register/options', {
      username,
      displayName,
      authenticatorAttachment,
    });

    const credential = await navigator.credentials.create(prepareCreationOptions(options));
    const verification = await postJson('/api/passkeys/register/verify', serializeAttestation(credential));

    log('Passkey registrada correctamente. Ahora puedes iniciar sesión.', verification);
    document.querySelector('#loginUsername').value = username;
    showPanel('login');
  } catch (error) {
    log(`Error al registrar: ${error.message}`);
  } finally {
    btnRegister.disabled = false;
  }
});

btnLogin.addEventListener('click', async () => {
  try {
    btnLogin.disabled = true;
    log('Solicitando opciones de autenticación...');

    const username = document.querySelector('#loginUsername').value;
    const options = await postJson('/api/passkeys/login/options', { username });
    const credential = await navigator.credentials.get(prepareRequestOptions(options));
    await postJson('/api/passkeys/login/verify', serializeAssertion(credential));

    window.location.href = '/bienvenido.html';
  } catch (error) {
    log(`Error al iniciar sesión: ${error.message}`);
  } finally {
    btnLogin.disabled = false;
  }
});

if (!window.PublicKeyCredential) {
  log('Este navegador no soporta WebAuthn/PublicKeyCredential. Prueba con Chrome, Edge, Firefox o Safari actualizado.');
}
