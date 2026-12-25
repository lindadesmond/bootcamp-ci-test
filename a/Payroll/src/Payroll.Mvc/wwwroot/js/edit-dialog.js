// A form in a Bootstrap modal (Week 12): fetch it, show it, post it.
import { ask, getHtml } from './payroll-fetch.js';

const dialog = document.querySelector('#edit-dialog');
const content = dialog?.querySelector('.modal-content');

export async function openEditDialog(url, onSaved) {
  show(await getHtml(url));
  const modal = bootstrap.Modal.getOrCreateInstance(dialog);
  modal.show();

  // onsubmit, not addEventListener: opening the dialog again replaces the
  // old handler instead of adding a second one
  content.onsubmit = async (event) => {
    event.preventDefault();
    const form = event.target;
    if (!$(form).valid()) {
      return; // Week 10's messages are on the page already
    }
    const save = form.querySelector('button[type="submit"]');
    save.disabled = true; // a double click saves once
    try {
      // FormData takes every field - the hidden anti-forgery token too
      const response = await ask(form.action, {
        method: 'POST',
        body: new FormData(form),
      });
      if (response.status === 422) {
        show(await response.text()); // the form again, with messages
      } else if (response.ok) {
        modal.hide();
        onSaved();
      } else {
        throw new Error(`The server answered ${response.status}.`);
      }
    } catch (error) {
      content.querySelector('.modal-body').prepend(message(error.message));
    } finally {
      save.disabled = false;
    }
  };
}

function show(html) {
  content.innerHTML = html;
  // The validation scripts read the page once, when it loads. This form is
  // new, so they must be told about it.
  $.validator.unobtrusive.parse(content.querySelector('form'));
}

function message(text) {
  const p = document.createElement('p');
  p.className = 'text-danger';
  p.textContent = `Not saved. ${text}`;
  return p;
}
