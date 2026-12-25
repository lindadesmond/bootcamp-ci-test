// The employee list (Week 12). The page works without this file: search,
// filter and page links are plain HTML. Here DataTables takes the table
// over and asks /employees/rows for each page.
import { openEditDialog } from './edit-dialog.js';

const element = document.querySelector('#employees');
if (element) {
  document.querySelectorAll('[data-no-js]').forEach((e) => e.remove());
  const department = document.querySelector('#department');

  // What people typed is TEXT. DataTables puts what a renderer returns into
  // the page as HTML, so every column of data goes through text().
  const text = DataTable.render.text();

  const link = (href, label, className = '') => {
    const a = document.createElement('a');
    a.href = href;
    a.textContent = label; // textContent, never innerHTML
    a.className = className;
    return a;
  };

  const columns = [
    {
      data: 'staffId',
      name: 'staffId',
      render: (id) => link(`/employees/${id}`, id),
    },
    { data: 'name', name: 'name', render: text },
    { data: 'department', name: 'department', render: text },
    { data: 'kind', orderable: false, render: text },
    { data: 'status', orderable: false, render: text },
    { data: 'hireDate', name: 'hireDate', render: text },
  ];
  // Razor writes a C# bool as the TEXT True or False: 'False' is not false
  if (element.dataset.canChange === 'True') {
    columns.push({
      data: 'staffId',
      orderable: false,
      // the whole row comes third: nobody edits a person who has left
      render: (id, _type, row) =>
        row.status === 'Exited'
          ? ''
          : link(`/employees/${id}/edit`, 'Edit',
              'btn btn-outline-primary btn-sm'),
    });
  }

  const table = new DataTable(element, {
    serverSide: true, // each page, search and order is a question to the server
    processing: true,
    searchDelay: 300, // wait until the typing stops
    pageLength: 10,
    lengthMenu: [10, 25, 50],
    order: [[1, 'asc']],
    search: { search: element.dataset.search ?? '' },
    columns,
    ajax: {
      url: '/employees/rows',
      data: (d) => {
        d.department = department.value; // one more thing to send
      },
      error: (xhr) => {
        if (xhr.status === 401) {
          location.reload(); // signed out: the page shows the sign-in form
        }
        table.processing(false);
        document.querySelector('#message-area').textContent =
          'The list could not be loaded. Please try again.';
      },
    },
  });

  department.addEventListener('change', () => table.draw());

  // One listener for the whole table: the rows come and go
  element.addEventListener('click', (event) => {
    const edit = event.target.closest('a[href$="/edit"]');
    if (edit) {
      event.preventDefault();
      // draw(false): the same page again, not back to page 1
      openEditDialog(`${edit.pathname}-form`, () => table.draw(false));
    }
  });
}
