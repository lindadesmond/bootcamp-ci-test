// Asking our own server from a script (Week 12). Every page script uses
// this, so "the session has ended" is handled in ONE place.

// fetch() is content with any answer, even a 404 or a 500: it only fails
// when there is no answer at all. So the caller looks at the status.
export async function ask(url, options = {}) {
  const response = await fetch(url, {
    ...options,
    // Tells the server a script is asking. Without a session it then
    // answers 401 instead of sending the sign-in PAGE, which would land
    // in the middle of ours.
    headers: { 'X-Requested-With': 'XMLHttpRequest', ...options.headers },
  });
  if (response.status === 401) {
    location.reload(); // the page itself asks: the server shows sign-in
    throw new Error('Your session has ended.');
  }
  return response;
}

// A POST without a form (Week 14). The token is on the page - a page of
// another site cannot read it - and travels in a header.
export async function post(url) {
  const token = document.querySelector(
    'input[name="__RequestVerificationToken"]').value;
  const response = await ask(url, {
    method: 'POST',
    headers: { RequestVerificationToken: token },
  });
  if (!response.ok) {
    throw new Error(`The server answered ${response.status}.`);
  }
  return response;
}

// A piece of HTML made by our own server (a partial view)
export async function getHtml(url, options) {
  const response = await ask(url, options);
  if (!response.ok) {
    throw new Error(`The server answered ${response.status}.`);
  }
  return response.text();
}
