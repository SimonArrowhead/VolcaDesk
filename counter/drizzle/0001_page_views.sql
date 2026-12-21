CREATE TABLE page_views (
  id INTEGER PRIMARY KEY CHECK(id = 1),
  visits INTEGER NOT NULL CHECK(visits >= 0)
);
