FROM postgres:17
COPY backup.sh /backup.sh
COPY nightly.sh /nightly.sh
CMD ["bash", "/nightly.sh"]