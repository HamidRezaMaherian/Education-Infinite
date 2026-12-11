// Function to submit form via traditional HTTP POST
function submitFormViaPost(formDataJson, actionUrl) {
   try {
      const formData = JSON.parse(formDataJson);
      const form = document.createElement('form');
      form.method = 'POST';
      form.action = actionUrl;
      form.style.display = 'none';

      // Add CSRF token (if available)
      const csrfToken = document.querySelector('input[name="__RequestVerificationToken"]');
      if (csrfToken) {
         const tokenInput = document.createElement('input');
         tokenInput.type = 'hidden';
         tokenInput.name = '__RequestVerificationToken';
         tokenInput.value = csrfToken.value;
         form.appendChild(tokenInput);
      }

      // Add form data fields
      for (const [key, value] of Object.entries(formData)) {
         const input = document.createElement('input');
         input.type = 'hidden';
         input.name = key;
         input.value = value || '';
         form.appendChild(input);
      }

      document.body.appendChild(form);
      form.submit();

   } catch (error) {
      console.error('Error submitting form:', error);
   }
}

// Alternative: Form submission with fetch API (stays on page)
async function submitFormViaFetch(formDataJson, actionUrl) {
   try {
      const formData = JSON.parse(formDataJson);
      const csrfToken = document.querySelector('input[name="__RequestVerificationToken"]')?.value;

      const response = await fetch(actionUrl, {
         method: 'POST',
         headers: {
            'Content-Type': 'application/json',
            'RequestVerificationToken': csrfToken || ''
         },
         body: JSON.stringify(formData)
      });

      if (response.redirected) {
         // If the server redirects, follow the redirect
         window.location.href = response.url;
      } else if (response.ok) {
         // Handle successful response
         const result = await response.json();
         console.log('Form submitted successfully:', result);
         // You can trigger Blazor events here using DotNet.invokeMethodAsync
      } else {
         console.error('Form submission failed:', response.status);
      }
   } catch (error) {
      console.error('Error submitting form:', error);
   }
}

// Function to create and submit a form with file uploads
function submitFormWithFiles(formDataJson, actionUrl, fileInputId) {
   try {
      const formData = JSON.parse(formDataJson);
      const form = document.createElement('form');
      form.method = 'POST';
      form.action = actionUrl;
      form.enctype = 'multipart/form-data';
      form.style.display = 'none';

      // Add CSRF token
      const csrfToken = document.querySelector('input[name="__RequestVerificationToken"]');
      if (csrfToken) {
         const tokenInput = csrfToken.cloneNode(true);
         form.appendChild(tokenInput);
      }

      // Add form data
      for (const [key, value] of Object.entries(formData)) {
         const input = document.createElement('input');
         input.type = 'hidden';
         input.name = key;
         input.value = value || '';
         form.appendChild(input);
      }

      // Add file inputs if specified
      if (fileInputId) {
         const fileInput = document.getElementById(fileInputId);
         if (fileInput && fileInput.files.length > 0) {
            const newFileInput = fileInput.cloneNode(true);
            form.appendChild(newFileInput);
         }
      }

      document.body.appendChild(form);
      form.submit();

   } catch (error) {
      console.error('Error submitting form with files:', error);
   }
}