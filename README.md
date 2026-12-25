# Cinema Ticket Booking

**Internet Programming Final Exam** – Baker Marshoud

**Open the website:** https://bekirbm.github.io/cinema-ticket-booking/

## Question 1

### a.

HTML is the content of the page, like text, images, and buttons.

CSS makes the page look good with colors, fonts, and layout.

JavaScript makes the page interactive, like react when you click the button.

### b.

**Inline CSS** is written inside the HTML tag and styles only that element:

```html
<p style="color: red;">Hello</p>
```

**Internal CSS** is written in a `<style>` tag in the `<head>` and styles only that page:

```html
<style> p { color: blue } </style>
```

**External CSS** is written in a separate `.css` file and can style many pages:

```html
<link rel="stylesheet" href="style.css">
```

### c.

The DOM is the browser's map of everything on the page, and JavaScript uses it to find things and change them, for example:

```js
document.getElementById("text").innerHTML = "bye";
```

finds the element named "text" and changes its content from "Hello" to "Bye".

## Question 2

![The website: movies and ticket prices](docs/website.png)

Without discount:

![Booking without the student discount, 200 TL](docs/without-discount.png)

With discount:

![Booking with the student discount, 180 TL](docs/with-discount.png)

### JavaScript Code explanation

I get the price of the movie and multiply it by the number of tickets. If the person is a student, I take off 10% then I show the total on the page.

So first we have a total of prices per ticket with how many tickets we have, so

```js
subtotal = prices[movie.value] * Number(tickets.value)
```

which is prices * tickets.

Second we provide a variable called

```js
discount = subtotal * 10 / 100;
```

which is equals to total price of prices and tickets and we take 10% of it.

Third we minus the subtotal with the discount so we make it

```js
total = subtotal - discount;
```

---

The exam answers, the pictures and the link above are about the first version of the website, which works on its own (it is in `docs`). In `CinemaBooking` the website is joined with a C# desktop app, which gives it the movies, prices and seats, so that version only works while the app is running.

To run the joined version on Windows with the .NET 8 SDK or newer: `dotnet run --project CinemaBooking`, choose **Yes** for the demo data, then open http://localhost:5080.
