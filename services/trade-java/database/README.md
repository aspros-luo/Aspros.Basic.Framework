# Database

Trade database objects are created explicitly by operators. The service uses Hibernate with `ddl-auto: none`; it will not create or alter schema at startup.

DDL will be added after the legacy table/column mapping and aggregate persistence design are verified against the source mappings. Do not point this service at a production database yet.
